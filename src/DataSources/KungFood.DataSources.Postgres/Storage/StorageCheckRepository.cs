using KungFood.Domain.Storage;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Storage;

internal sealed class StorageCheckRepository(KungFoodDbContext db) : IStorageCheckRepository
{
    public async Task AddAsync(
        Domain.Storage.StorageCheck check,
        CancellationToken cancellationToken = default
    )
    {
        db.StorageChecks.Add(
            new StorageCheck
            {
                Id = Guid.CreateVersion7(),
                Kind = check.Kind,
                RanAt = check.RanAt.ToUniversalTime(),
                ObjectsListed = check.ObjectsListed,
                RowsAdded = check.RowsAdded,
                UnrecordedCount = check.UnrecordedCount,
                UnrecordedBytes = check.UnrecordedBytes,
                MissingCount = check.MissingCount,
                MissingBytes = check.MissingBytes,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<DateTimeOffset?> FindLastRunTimeAsync(
        StorageCheckKind kind,
        CancellationToken cancellationToken = default
    ) =>
        await db
            .StorageChecks.AsNoTracking()
            .Where(c => c.Kind == kind)
            .MaxAsync(c => (DateTimeOffset?)c.RanAt, cancellationToken);

    public async Task<Domain.Storage.StorageCheck?> FindLatestAsync(
        StorageCheckKind kind,
        CancellationToken cancellationToken = default
    ) =>
        await db
            .StorageChecks.AsNoTracking()
            .Where(c => c.Kind == kind)
            .OrderByDescending(c => c.RanAt)
            .Select(c => new Domain.Storage.StorageCheck(
                c.Kind,
                c.RanAt,
                c.ObjectsListed,
                c.RowsAdded,
                c.UnrecordedCount,
                c.UnrecordedBytes,
                c.MissingCount,
                c.MissingBytes
            ))
            .FirstOrDefaultAsync(cancellationToken);
}
