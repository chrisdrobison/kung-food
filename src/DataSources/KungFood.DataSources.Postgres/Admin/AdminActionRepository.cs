using KungFood.Domain.Admin;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class AdminActionRepository(KungFoodDbContext db) : IAdminActionRepository
{
    public async Task<AdminActionPage> ListAsync(
        Guid? admin,
        Guid? target,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    )
    {
        var matching = db.AdminActions.AsNoTracking();
        if (admin is { } adminId)
            matching = matching.Where(a => a.AdminAccountId == adminId);
        if (target is { } targetId)
            matching = matching.Where(a => a.TargetId == targetId);

        var total = await matching.CountAsync(cancellationToken);
        var rows = await matching
            .OrderByDescending(a => a.At)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var adminIds = rows.Select(a => a.AdminAccountId).Distinct().ToList();
        var names = await db
            .Accounts.AsNoTracking()
            .Where(a => adminIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.DisplayName, cancellationToken);

        return new AdminActionPage(
            [
                .. rows.Select(a => new AdminActionEntry(
                    a.Id,
                    a.AdminAccountId,
                    a.AdminEmail,
                    names.GetValueOrDefault(a.AdminAccountId),
                    AdminActionNames.ParseActionKind(a.Action),
                    AdminActionNames.ParseTargetKind(a.TargetKind),
                    a.TargetId,
                    a.TargetName,
                    a.Details,
                    a.At
                )),
            ],
            total,
            page,
            pageSize
        );
    }
}
