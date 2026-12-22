using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Households;

internal sealed class HouseholdDeletionNoticeRepository(KungFoodDbContext db)
    : IHouseholdDeletionNoticeRepository
{
    public async Task<IReadOnlyList<Domain.Households.HouseholdDeletionNotice>> ListAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        await db
            .HouseholdDeletionNotices.AsNoTracking()
            .Where(n => n.AccountId == accountId)
            .OrderByDescending(n => n.DeletedAt)
            .ThenBy(n => n.Id)
            .Select(n => new Domain.Households.HouseholdDeletionNotice(
                n.Id,
                n.HouseholdName,
                n.DeletedBy,
                n.DeletedAt
            ))
            .ToListAsync(cancellationToken);

    public Task DismissAsync(
        Guid accountId,
        Guid noticeId,
        CancellationToken cancellationToken = default
    ) =>
        db
            .HouseholdDeletionNotices.Where(n => n.Id == noticeId && n.AccountId == accountId)
            .ExecuteDeleteAsync(cancellationToken);
}
