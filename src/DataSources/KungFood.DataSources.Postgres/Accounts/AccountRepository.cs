using KungFood.DataSources.Postgres.Admin;
using KungFood.DataSources.Postgres.Households;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KungFood.DataSources.Postgres.Accounts;

internal sealed class AccountRepository(KungFoodDbContext db) : IAccountRepository
{
    public Task<bool> EmailInUseAsync(
        string email,
        CancellationToken cancellationToken = default
    ) => db.Accounts.AnyAsync(a => a.Email == email, cancellationToken);

    public Task<Domain.Accounts.AccountRegistration> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.Passkey passkey,
        Domain.Accounts.FirstHousehold household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    )
    {
        var row = NewAccount(account, createdAt);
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

    public Task<Domain.Accounts.AccountRegistration> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.ExternalLogin login,
        Domain.Accounts.FirstHousehold household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    )
    {
        var row = NewAccount(account, createdAt);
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

    public Task<Domain.Accounts.AccountRegistration> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.StoredPassword password,
        Domain.Accounts.FirstHousehold household,
        DateTimeOffset createdAt,
        bool mayBeFirstAdmin,
        CancellationToken cancellationToken = default
    ) =>
        SaveNewAccountAsync(
            NewAccount(account, createdAt),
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

    private static Account NewAccount(Domain.Accounts.Account account, DateTimeOffset createdAt) =>
        new()
        {
            Id = account.Id,
            Email = account.Email,
            DisplayName = account.DisplayName,
            CreatedAt = createdAt,
        };

    private async Task<Domain.Accounts.AccountRegistration> SaveNewAccountAsync(
        Account row,
        AccountPassword? password,
        Domain.Accounts.FirstHousehold first,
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
            return Domain.Accounts.AccountRegistration.InvitationNotUsable;

        try
        {
            return await db.InHouseholdAsync(
                householdId,
                () =>
                    db.InTransactionAsync(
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
                                return Domain.Accounts.AccountRegistration.InvitationNotUsable;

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
                                return Domain.Accounts.AccountRegistration.InvitationNotUsable;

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
                            return Domain.Accounts.AccountRegistration.Registered;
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
            return Domain.Accounts.AccountRegistration.EmailTaken;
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

    public async Task<Domain.Accounts.AccountStatus> StatusAsync(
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

    public async Task<IReadOnlyList<Domain.Accounts.Passkey>> PasskeysAsync(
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

    public Task<Domain.Accounts.SignInMethodRemoval> RemovePasskeyAsync(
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

    public async Task<IReadOnlyList<Domain.Accounts.ExternalLogin>> ExternalLoginsAsync(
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

    public Task<Domain.Accounts.SignInMethodRemoval> RemoveExternalLoginAsync(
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

    public async Task<Domain.Accounts.StoredPassword?> PasswordAsync(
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
    )?> PasswordByEmailAsync(string email, CancellationToken cancellationToken = default)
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

    // The increment is one statement, and its row lock is held until the transaction ends, so attempts at the same moment are all counted.
    public Task<DateTimeOffset?> RecordWrongPasswordAsync(
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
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

                var until = Domain.Accounts.PasswordRules.LockedUntil(wrong, now);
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

    public Task<Domain.Accounts.SignInMethodRemoval> RemovePasswordAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        RemoveSignInMethodAsync(
            accountId,
            db.AccountPasswords.Where(p => p.AccountId == accountId),
            cancellationToken
        );

    // Every removal for an account takes this lock first, so the count and the delete are one step: two removals,
    // or a passkey beside a login or a password, cannot each see the other's way in and both go.
    private Task<Domain.Accounts.SignInMethodRemoval> RemoveSignInMethodAsync<T>(
        Guid accountId,
        IQueryable<T> target,
        CancellationToken cancellationToken
    )
        where T : class =>
        db.InTransactionAsync(
            async () =>
            {
                var key = $"sign-in-methods:{accountId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );
                if (!await target.AnyAsync(cancellationToken))
                    return Domain.Accounts.SignInMethodRemoval.NotFound;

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
                    return Domain.Accounts.SignInMethodRemoval.WouldLeaveNone;

                await target.ExecuteDeleteAsync(cancellationToken);
                return Domain.Accounts.SignInMethodRemoval.Removed;
            },
            cancellationToken
        );
}
