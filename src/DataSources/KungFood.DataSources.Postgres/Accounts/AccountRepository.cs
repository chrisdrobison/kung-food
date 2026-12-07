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

    public Task<bool> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.Passkey passkey,
        Domain.Households.Household household,
        CancellationToken cancellationToken = default
    )
    {
        var row = NewAccount(account);
        row.Passkeys.Add(passkey.ToRow(account.Id));
        return SaveNewAccountAsync(
            row,
            household,
            [AccountEntityNames.EmailIndex],
            cancellationToken
        );
    }

    public Task<bool> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.ExternalLogin login,
        Domain.Households.Household household,
        CancellationToken cancellationToken = default
    )
    {
        var row = NewAccount(account);
        row.ExternalLogins.Add(login.ToRow(account.Id));
        return SaveNewAccountAsync(
            row,
            household,
            [AccountEntityNames.EmailIndex, AccountEntityNames.ExternalLoginKey],
            cancellationToken
        );
    }

    private static Account NewAccount(Domain.Accounts.Account account) =>
        new()
        {
            Id = account.Id,
            Email = account.Email,
            DisplayName = account.DisplayName,
        };

    private async Task<bool> SaveNewAccountAsync(
        Account row,
        Domain.Households.Household household,
        string[] refusedConstraints,
        CancellationToken cancellationToken
    )
    {
        db.Accounts.Add(row);
        db.Households.Add(household.ToRow());

        try
        {
            await db.InHouseholdAsync(
                household.Id,
                () => db.SaveChangesAsync(cancellationToken),
                cancellationToken
            );
            return true;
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
            return false;
        }
    }

    public async Task<Domain.Accounts.Account?> FindAsync(
        Guid id,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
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

    public async Task<bool> RemovePasskeyAsync(
        Guid accountId,
        byte[] credentialId,
        CancellationToken cancellationToken = default
    ) =>
        await db
            .Passkeys.Where(p => p.AccountId == accountId && p.CredentialId == credentialId)
            .ExecuteDeleteAsync(cancellationToken) > 0;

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
}
