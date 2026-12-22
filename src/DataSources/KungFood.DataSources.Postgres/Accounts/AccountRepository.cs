using KungFood.DataSources.Postgres.Admin;
using KungFood.DataSources.Postgres.Households;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KungFood.DataSources.Postgres.Accounts;

internal sealed class AccountRepository(KungFoodDbContext db) : IAccountRepository
{
    public Task<bool> IsEmailInUseAsync(
        string email,
        CancellationToken cancellationToken = default
    ) => db.Accounts.AnyAsync(a => a.Email == email, cancellationToken);

    public Task<Domain.Accounts.AccountRegistrationResult> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.Passkey passkey,
        Domain.Accounts.FirstHouseholdSource household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    )
    {
        var row = CreateAccountRow(account, createdAt);
        row.Passkeys.Add(passkey.ToRow(account.Id));
        return SaveNewAccountAsync(
            row,
            null,
            household,
            createdAt,
            mayBeFirstAdmin,
            [AccountEntityNames.EmailIndex],
            cancellationToken
        );
    }

    public Task<Domain.Accounts.AccountRegistrationResult> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.ExternalLogin login,
        Domain.Accounts.FirstHouseholdSource household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    )
    {
        var row = CreateAccountRow(account, createdAt);
        row.ExternalLogins.Add(login.ToRow(account.Id));
        return SaveNewAccountAsync(
            row,
            null,
            household,
            createdAt,
            mayBeFirstAdmin,
            [AccountEntityNames.EmailIndex, AccountEntityNames.ExternalLoginKey],
            cancellationToken
        );
    }

    public Task<Domain.Accounts.AccountRegistrationResult> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.StoredPassword password,
        Domain.Accounts.FirstHouseholdSource household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    ) =>
        SaveNewAccountAsync(
            CreateAccountRow(account, createdAt),
            new AccountPassword
            {
                AccountId = account.Id,
                Hash = password.Hash,
                SetAt = password.SetAt,
            },
            household,
            createdAt,
            mayBeFirstAdmin,
            [AccountEntityNames.EmailIndex],
            cancellationToken
        );

    private static Account CreateAccountRow(
        Domain.Accounts.Account account,
        DateTimeOffset createdAt
    ) =>
        new()
        {
            Id = account.Id,
            Email = account.Email,
            DisplayName = account.DisplayName,
            CreatedAt = createdAt,
        };

    private async Task<Domain.Accounts.AccountRegistrationResult> SaveNewAccountAsync(
        Account row,
        AccountPassword? password,
        Domain.Accounts.FirstHouseholdSource first,
        DateTimeOffset now,
        bool mayBeFirstAdmin,
        string[] refusedConstraints,
        CancellationToken cancellationToken
    )
    {
        Guid householdId;
        Guid? invitationId = null;
        if (first.Started is { } started)
            householdId = started.Id;
        else if (
            await db
                .Invitations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(i =>
                    i.TokenHash == first.InvitationHash
                    && i.UsedAt == null
                    && i.RevokedAt == null
                    && i.ExpiresAt > now
                )
                .Select(i => new { i.HouseholdId, i.Id })
                .FirstOrDefaultAsync(cancellationToken) is
            { } invitation
        )
        {
            householdId = invitation.HouseholdId;
            invitationId = invitation.Id;
        }
        else
            return Domain.Accounts.AccountRegistrationResult.InvitationNotUsable;

        try
        {
            return await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db.RunInTransactionAsync(
                        async () =>
                        {
                            // The claim comes first, so a lost race writes nothing; the row lock makes a second claim wait, then match nothing.
                            if (
                                invitationId is { } id
                                && await db
                                    .Invitations.Where(i =>
                                        i.HouseholdId == householdId
                                        && i.Id == id
                                        && i.UsedAt == null
                                        && i.RevokedAt == null
                                        && i.ExpiresAt > now
                                    )
                                    .ExecuteUpdateAsync(
                                        set =>
                                            set.SetProperty(i => i.UsedAt, now)
                                                .SetProperty(i => i.UsedBy, row.Id),
                                        cancellationToken
                                    ) == 0
                            )
                                return Domain
                                    .Accounts
                                    .AccountRegistrationResult
                                    .InvitationNotUsable;

                            if (
                                first.SignUpInviteHash is { } inviteHash
                                && await db
                                    .SignUpInvites.Where(i =>
                                        i.TokenHash == inviteHash
                                        && i.UsedAt == null
                                        && i.RevokedAt == null
                                        && i.ExpiresAt > now
                                        && (i.Email == null || i.Email == row.Email)
                                    )
                                    .ExecuteUpdateAsync(
                                        set =>
                                            set.SetProperty(i => i.UsedAt, now)
                                                .SetProperty(i => i.UsedBy, row.Id),
                                        cancellationToken
                                    ) == 0
                            )
                                return Domain
                                    .Accounts
                                    .AccountRegistrationResult
                                    .InvitationNotUsable;

                            db.Accounts.Add(row);
                            if (password is not null)
                                db.AccountPasswords.Add(password);
                            if (first.Started is { } own)
                                db.Households.Add(own.ToRow());
                            else
                                db.HouseholdMembers.Add(
                                    new Member
                                    {
                                        HouseholdId = householdId,
                                        AccountId = row.Id,
                                        Role = Domain.Households.HouseholdRole.Member,
                                        JoinedAt = now,
                                    }
                                );
                            await db.SaveChangesAsync(cancellationToken);
                            if (mayBeFirstAdmin)
                                await db.GrantFirstInstanceAdminAsync(row.Id, cancellationToken);
                            return Domain.Accounts.AccountRegistrationResult.Registered;
                        },
                        cancellationToken
                    ),
                cancellationToken
            );
        }
        catch (DbUpdateException e)
            when (e.InnerException
                    is PostgresException
                    {
                        SqlState: PostgresErrorCodes.UniqueViolation,
                        ConstraintName: { } constraint,
                    }
                && refusedConstraints.Contains(constraint)
            )
        {
            return Domain.Accounts.AccountRegistrationResult.EmailTaken;
        }
    }

    public Task RecordSignInAsync(
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db
            .Accounts.Where(a => a.Id == accountId)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.LastSignInAt, at), cancellationToken);

    public async Task<Domain.Accounts.AccountStatus> GetStatusAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    )
    {
        var found = await db
            .Accounts.AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => new { Disabled = a.DisabledAt != null })
            .FirstOrDefaultAsync(cancellationToken);
        return found switch
        {
            null => Domain.Accounts.AccountStatus.NoSuchAccount,
            { Disabled: true } => Domain.Accounts.AccountStatus.Disabled,
            _ => Domain.Accounts.AccountStatus.Enabled,
        };
    }

    public async Task<Domain.Accounts.Account?> FindAsync(
        Guid id,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
        )?.ToDomain();

    public async Task<Domain.Accounts.Account?> FindByEmailAsync(
        string email,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db
                .Accounts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Email == email, cancellationToken)
        )?.ToDomain();

    public async Task<Domain.Accounts.Account?> FindByPasskeyAsync(
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db
                .Accounts.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Passkeys.Any(p => p.CredentialId == credentialId),
                    cancellationToken
                )
        )?.ToDomain();

    public async Task<IReadOnlyList<Domain.Accounts.Passkey>> ListPasskeysAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db
                    .Passkeys.AsNoTracking()
                    .Where(p => p.AccountId == accountId)
                    .OrderBy(p => p.CreatedAt)
                    .ToListAsync(cancellationToken)
            ).Select(p => p.ToDomain()),
        ];

    public async Task<Domain.Accounts.Passkey?> FindPasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db
                .Passkeys.AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.AccountId == accountId && p.CredentialId == credentialId,
                    cancellationToken
                )
        )?.ToDomain();

    public async Task<bool> RecordPasskeyUseAsync(
        Guid accountId,
        Domain.Accounts.Passkey passkey,
        CancellationToken cancellationToken = default
    )
    {
        var row = await db.Passkeys.FirstOrDefaultAsync(
            p => p.AccountId == accountId && p.CredentialId == passkey.CredentialId,
            cancellationToken
        );
        if (row is null)
            return false;

        row.SignCount = passkey.SignCount;
        row.IsUserVerified = passkey.IsUserVerified;
        row.IsBackedUp = passkey.IsBackedUp;
        row.Name = passkey.Name;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<Domain.Accounts.SignInMethodRemovalResult> RemovePasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) =>
        RemoveSignInMethodAsync(
            accountId,
            db.Passkeys.Where(p => p.AccountId == accountId && p.CredentialId == credentialId),
            cancellationToken
        );

    public async Task<Domain.Accounts.Account?> FindByExternalLoginAsync(
        string provider,
        string subject,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db
                .Accounts.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.ExternalLogins.Any(l => l.Provider == provider && l.Subject == subject),
                    cancellationToken
                )
        )?.ToDomain();

    public async Task<IReadOnlyList<Domain.Accounts.ExternalLogin>> ListExternalLoginsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db
                    .ExternalLogins.AsNoTracking()
                    .Where(l => l.AccountId == accountId)
                    .OrderBy(l => l.LinkedAt)
                    .ToListAsync(cancellationToken)
            ).Select(l => l.ToDomain()),
        ];

    public async Task<bool> AddExternalLoginAsync(
        Guid accountId,
        Domain.Accounts.ExternalLogin login,
        CancellationToken cancellationToken = default
    )
    {
        db.ExternalLogins.Add(login.ToRow(accountId));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException e)
            when (e.InnerException
                    is PostgresException
                    {
                        SqlState: PostgresErrorCodes.UniqueViolation,
                        ConstraintName: AccountEntityNames.ExternalLoginKey,
                    }
            )
        {
            return false;
        }
    }

    public Task<Domain.Accounts.SignInMethodRemovalResult> RemoveExternalLoginAsync(
        Guid accountId,
        string provider,
        string subject,
        CancellationToken cancellationToken = default
    ) =>
        RemoveSignInMethodAsync(
            accountId,
            db.ExternalLogins.Where(l =>
                l.AccountId == accountId && l.Provider == provider && l.Subject == subject
            ),
            cancellationToken
        );

    public async Task<Domain.Accounts.StoredPassword?> FindPasswordAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db
                .AccountPasswords.AsNoTracking()
                .FirstOrDefaultAsync(p => p.AccountId == accountId, cancellationToken)
        )?.ToDomain();

    public async Task<(
        Guid AccountId,
        Domain.Accounts.StoredPassword Password
    )?> FindPasswordByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var row = await db
            .AccountPasswords.AsNoTracking()
            .FirstOrDefaultAsync(
                p => db.Accounts.Any(a => a.Id == p.AccountId && a.Email == email),
                cancellationToken
            );
        return row is null ? null : (row.AccountId, row.ToDomain());
    }

    public async Task<bool> SetPasswordAsync(
        Guid accountId,
        string hash,
        DateTimeOffset setAt,
        CancellationToken cancellationToken = default
    )
    {
        if (!await db.Accounts.AnyAsync(a => a.Id == accountId, cancellationToken))
            return false;

        await db.SetPasswordAsync(accountId, hash, setAt, cancellationToken);
        return true;
    }

    /// <summary>Counts a wrong password and locks the account at the limit, safely under concurrency.</summary>
    public Task<DateTimeOffset?> RecordWrongPasswordAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                var rows = db.AccountPasswords.Where(p => p.AccountId == accountId);
                // A lock that has ended starts the count again, so one slip afterwards does not lock.
                await rows.ExecuteUpdateAsync(
                    set =>
                        set.SetProperty(
                                p => p.WrongAttempts,
                                p => p.LockedUntil <= now ? 1 : p.WrongAttempts + 1
                            )
                            .SetProperty(
                                p => p.LockedUntil,
                                p => p.LockedUntil <= now ? null : p.LockedUntil
                            ),
                    cancellationToken
                );
                var count = await rows.Select(p => (int?)p.WrongAttempts)
                    .FirstOrDefaultAsync(cancellationToken);
                if (count is not { } wrong)
                    return null;

                var until = Domain.Accounts.PasswordRules.GetLockoutEnd(wrong, now);
                if (until is not null)
                    await rows.ExecuteUpdateAsync(
                        set => set.SetProperty(p => p.LockedUntil, until),
                        cancellationToken
                    );
                return until;
            },
            cancellationToken
        );

    public async Task<bool> RecordRightPasswordAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        await db
            .AccountPasswords.Where(p =>
                p.AccountId == accountId && (p.LockedUntil == null || p.LockedUntil <= now)
            )
            .ExecuteUpdateAsync(
                set =>
                    set.SetProperty(p => p.WrongAttempts, 0)
                        .SetProperty(p => p.LockedUntil, (DateTimeOffset?)null),
                cancellationToken
            ) > 0;

    public Task<Domain.Accounts.SignInMethodRemovalResult> RemovePasswordAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        RemoveSignInMethodAsync(
            accountId,
            db.AccountPasswords.Where(p => p.AccountId == accountId),
            cancellationToken
        );

    /// <summary>
    /// Removes a sign-in method under the account's lock, so two removals at once cannot both go. Never removes the last one.
    /// </summary>
    private Task<Domain.Accounts.SignInMethodRemovalResult> RemoveSignInMethodAsync<T>(
        Guid accountId,
        IQueryable<T> target,
        CancellationToken cancellationToken
    )
        where T : class =>
        db.RunInTransactionAsync(
            async () =>
            {
                var key = $"sign-in-methods:{accountId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );
                if (!await target.AnyAsync(cancellationToken))
                    return Domain.Accounts.SignInMethodRemovalResult.NotFound;

                var ways =
                    await db.Passkeys.CountAsync(p => p.AccountId == accountId, cancellationToken)
                    + await db.ExternalLogins.CountAsync(
                        l => l.AccountId == accountId,
                        cancellationToken
                    )
                    + await db.AccountPasswords.CountAsync(
                        p => p.AccountId == accountId,
                        cancellationToken
                    );
                if (ways <= 1)
                    return Domain.Accounts.SignInMethodRemovalResult.WouldLeaveNone;

                await target.ExecuteDeleteAsync(cancellationToken);
                return Domain.Accounts.SignInMethodRemovalResult.Removed;
            },
            cancellationToken
        );
}
