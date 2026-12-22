using KungFood.Domain.Admin;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class InstanceAdminRepository(KungFoodDbContext db) : IInstanceAdminRepository
{
    public Task<bool> IsAdminAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        db.InstanceAdmins.AnyAsync(a => a.AccountId == accountId, cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        db.InstanceAdmins.CountAsync(cancellationToken);

    public Task<AdminActionResult> GrantAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                if (await FindEmailAsync(accountId, cancellationToken) is not { } targetEmail)
                    return AdminActionResult.NoSuchAccount;
                if (
                    await db.InstanceAdmins.AnyAsync(
                        a => a.AccountId == accountId,
                        cancellationToken
                    )
                )
                    return AdminActionResult.Unchanged;

                db.InstanceAdmins.Add(
                    new InstanceAdmin
                    {
                        AccountId = accountId,
                        GrantedBy = adminId,
                        GrantedAt = at,
                    }
                );
                await RecordAsync(
                    adminId,
                    accountId,
                    targetEmail,
                    AdminActionNames.Granted,
                    at,
                    cancellationToken
                );
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    public Task<AdminActionResult> RevokeAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                if (await FindEmailAsync(accountId, cancellationToken) is not { } targetEmail)
                    return AdminActionResult.NoSuchAccount;
                var row = await db.InstanceAdmins.FirstOrDefaultAsync(
                    a => a.AccountId == accountId,
                    cancellationToken
                );
                if (row is null)
                    return AdminActionResult.Unchanged;
                if (
                    await IsEnabledAsync(accountId, cancellationToken)
                    && !await db.InstanceAdmins.AnyAsync(
                        a =>
                            a.AccountId != accountId
                            && db.Accounts.Any(e => e.Id == a.AccountId && e.DisabledAt == null),
                        cancellationToken
                    )
                )
                    return AdminActionResult.LastAdmin;

                db.InstanceAdmins.Remove(row);
                await RecordAsync(
                    adminId,
                    accountId,
                    targetEmail,
                    AdminActionNames.Revoked,
                    at,
                    cancellationToken
                );
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    public Task<AdminActionResult> DisableAccountAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                var account = await db.Accounts.FirstOrDefaultAsync(
                    a => a.Id == accountId,
                    cancellationToken
                );
                if (account is null)
                    return AdminActionResult.NoSuchAccount;
                if (accountId == adminId)
                    return AdminActionResult.OwnAccount;
                if (account.DisabledAt is not null)
                    return AdminActionResult.Unchanged;
                if (
                    await db.InstanceAdmins.AnyAsync(
                        a => a.AccountId == accountId,
                        cancellationToken
                    )
                    && !await db.InstanceAdmins.AnyAsync(
                        a =>
                            a.AccountId != accountId
                            && db.Accounts.Any(e => e.Id == a.AccountId && e.DisabledAt == null),
                        cancellationToken
                    )
                )
                    return AdminActionResult.LastAdmin;

                account.DisabledAt = at;
                await RecordAsync(
                    adminId,
                    accountId,
                    account.Email,
                    AdminActionNames.Disabled,
                    at,
                    cancellationToken
                );
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    public Task<AdminActionResult> EnableAccountAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                var account = await db.Accounts.FirstOrDefaultAsync(
                    a => a.Id == accountId,
                    cancellationToken
                );
                if (account is null)
                    return AdminActionResult.NoSuchAccount;
                if (account.DisabledAt is null)
                    return AdminActionResult.Unchanged;

                account.DisabledAt = null;
                await RecordAsync(
                    adminId,
                    accountId,
                    account.Email,
                    AdminActionNames.Enabled,
                    at,
                    cancellationToken
                );
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    private Task<bool> IsEnabledAsync(Guid accountId, CancellationToken cancellationToken) =>
        db.Accounts.AnyAsync(a => a.Id == accountId && a.DisabledAt == null, cancellationToken);

    private Task<string?> FindEmailAsync(Guid accountId, CancellationToken cancellationToken) =>
        db
            .Accounts.AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => (string?)a.Email)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task RecordAsync(
        Guid adminId,
        Guid targetId,
        string targetEmail,
        string action,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
        db.AdminActions.Add(
            new AdminAction
            {
                Id = Guid.NewGuid(),
                AdminAccountId = adminId,
                AdminEmail = await FindEmailAsync(adminId, cancellationToken) ?? "",
                Action = action,
                TargetKind = AdminActionNames.Account,
                TargetId = targetId,
                TargetName = targetEmail,
                At = at,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }
}
