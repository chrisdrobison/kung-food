using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class InstanceAdminRepository(KungFoodDbContext db) : IInstanceAdminRepository
{
    public Task<bool> IsAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        db.InstanceAdmins.AnyAsync(a => a.AccountId == accountId, cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        db.InstanceAdmins.CountAsync(cancellationToken);
}
