using KungFood.Domain.Admin;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class InstanceAdminRepository(KungFoodDbContext db) : IInstanceAdminRepository
{
    public Task<bool> IsAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        db.InstanceAdmins.AnyAsync(a => a.AccountId == accountId, cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        db.InstanceAdmins.CountAsync(cancellationToken);

    public Task<AdminChange> GrantAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                if (await EmailOfAsync(accountId, cancellationToken) is not { } targetEmail)
                    return AdminChange.NoSuchAccount;
                if (
                    await db.InstanceAdmins.AnyAsync(
                        a => a.AccountId == accountId,
                        cancellationToken
                    )
                )
                    return AdminChange.Unchanged;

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
                return AdminChange.Changed;
            },
            cancellationToken
        );

    public Task<AdminChange> RevokeAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                if (await EmailOfAsync(accountId, cancellationToken) is not { } targetEmail)
                    return AdminChange.NoSuchAccount;
                var row = await db.InstanceAdmins.FirstOrDefaultAsync(
                    a => a.AccountId == accountId,
                    cancellationToken
                );
                if (row is null)
                    return AdminChange.Unchanged;
                if (await db.InstanceAdmins.CountAsync(cancellationToken) <= 1)
                    return AdminChange.LastAdmin;

                db.InstanceAdmins.Remove(row);
                await RecordAsync(
                    adminId,
                    accountId,
                    targetEmail,
                    AdminActionNames.Revoked,
                    at,
                    cancellationToken
                );
                return AdminChange.Changed;
            },
            cancellationToken
        );

    private Task<string?> EmailOfAsync(Guid accountId, CancellationToken cancellationToken) =>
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
                AdminEmail = await EmailOfAsync(adminId, cancellationToken) ?? "",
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
