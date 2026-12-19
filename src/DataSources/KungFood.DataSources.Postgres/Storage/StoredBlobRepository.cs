using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Storage;

internal sealed class StoredBlobRepository(KungFoodDbContext db) : IStoredBlobRepository
{
    private const int BatchSize = 1000;

    // An upsert, so a backfill that listed the blob before this row was written cannot make the store fail.
    public Task AddAsync(
        Guid householdId,
        Domain.Storage.StoredBlob blob,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "StoredBlobs" ("HouseholdId", "BlobId", "Bytes", "Kind", "StoredAt")
                    VALUES ({householdId}, {blob.Blob.Value}, {blob.Bytes}, {blob.Kind.ToString()}, {blob.StoredAt.ToUniversalTime()})
                    ON CONFLICT ("HouseholdId", "BlobId")
                    DO UPDATE SET "Bytes" = EXCLUDED."Bytes", "Kind" = EXCLUDED."Kind"
                    """,
                    cancellationToken
                ),
            cancellationToken
        );

    public Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
                await db
                    .StoredBlobs.Where(b => b.HouseholdId == householdId && b.BlobId == id.Value)
                    .ExecuteDeleteAsync(cancellationToken) > 0,
            cancellationToken
        );

    public Task<long> TotalBytesAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
                await db
                    .StoredBlobs.AsNoTracking()
                    .Where(b => b.HouseholdId == householdId)
                    .SumAsync(b => (long?)b.Bytes, cancellationToken)
                ?? 0L,
            cancellationToken
        );

    public Task<Domain.Storage.StoredBlob?> FindAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
                await db
                    .StoredBlobs.AsNoTracking()
                    .Where(b => b.HouseholdId == householdId && b.BlobId == id.Value)
                    .SingleOrDefaultAsync(cancellationToken)
                    is { } row
                    ? ToDomain(row)
                    : null,
            cancellationToken
        );

    public async Task<IReadOnlyList<Domain.Storage.StoredBlob>> ListStoredBeforeAsync(
        DateTimeOffset before,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db
                    .StoredBlobs.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(b => b.StoredAt < before.ToUniversalTime())
                    .ToListAsync(cancellationToken)
            ).Select(ToDomain),
        ];

    public async Task<int> AddMissingAsync(
        IReadOnlyCollection<Domain.Storage.StoredBlob> found,
        CancellationToken cancellationToken = default
    )
    {
        var added = 0;
        foreach (var batch in found.Chunk(BatchSize))
        {
            var households = batch.Select(b => b.HouseholdId).ToArray();
            var ids = batch.Select(b => b.Blob.Value).ToArray();
            var sizes = batch.Select(b => b.Bytes).ToArray();
            var kinds = batch.Select(b => b.Kind.ToString()).ToArray();
            var times = batch.Select(b => b.StoredAt.ToUniversalTime()).ToArray();

            added += await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "StoredBlobs" ("HouseholdId", "BlobId", "Bytes", "Kind", "StoredAt")
                SELECT f.household, f.blob, f.bytes, f.kind, f.stored_at
                FROM unnest({households}, {ids}, {sizes}, {kinds}, {times})
                    AS f(household, blob, bytes, kind, stored_at)
                WHERE EXISTS (SELECT 1 FROM "Households" h WHERE h."Id" = f.household)
                ON CONFLICT ("HouseholdId", "BlobId") DO NOTHING
                """,
                cancellationToken
            );
        }

        return added;
    }

    private static Domain.Storage.StoredBlob ToDomain(StoredBlob row) =>
        new(row.HouseholdId, new BlobId(row.BlobId), row.Bytes, row.Kind, row.StoredAt);
}
