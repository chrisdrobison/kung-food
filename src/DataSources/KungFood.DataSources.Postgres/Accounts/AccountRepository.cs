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

    public async Task<bool> RegisterAsync(
        Domain.Accounts.Account account,
        Domain.Accounts.Passkey passkey,
        Domain.Households.Household household,
        CancellationToken cancellationToken = default
    )
    {
        var row = new Account
        {
            Id = account.Id,
            Email = account.Email,
            DisplayName = account.DisplayName,
        };
        row.Passkeys.Add(passkey.ToRow(account.Id));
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
                        ConstraintName: AccountEntityNames.EmailIndex,
                    }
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
}
