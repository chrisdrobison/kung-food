using KungFood.Domain.Archives;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.ArchiveRestores;

internal sealed class ArchiveRestoreRepository(KungFoodDbContext db) : IArchiveRestoreRepository
{
    private static readonly ArchiveRestoreStatus[] Open =
    [
        ArchiveRestoreStatus.Queued,
        ArchiveRestoreStatus.Running,
    ];

    public Task AddAsync(
        Guid householdId,
        Domain.Archives.ArchiveRestore restore,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                db.ArchiveRestores.Add(restore.ToRow(householdId));
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<Domain.Archives.ArchiveRestore?> FindAsync(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .ArchiveRestores.AsNoTracking()
                        .Where(r => r.HouseholdId == householdId && r.Id == restoreId)
                        .FirstOrDefaultAsync(cancellationToken),
                cancellationToken
            )
        )?.ToDomain();

    public async Task<IReadOnlyList<Domain.Archives.ArchiveRestore>> ListAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .ArchiveRestores.AsNoTracking()
                            .Where(r => r.HouseholdId == householdId)
                            .OrderByDescending(r => r.StartedAt)
                            .ThenByDescending(r => r.Id)
                            .Take(limit)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(r => r.ToDomain()),
        ];

    public async Task<bool> MarkRunningAsync(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .ArchiveRestores.Where(r =>
                        r.HouseholdId == householdId && r.Id == restoreId && Open.Contains(r.Status)
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(r => r.Status, ArchiveRestoreStatus.Running),
                        cancellationToken
                    ),
            cancellationToken
        ) == 1;

    public async Task<bool> RecordProgressAsync(
        Guid householdId,
        Guid restoreId,
        int total,
        int done,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .ArchiveRestores.Where(r =>
                        r.HouseholdId == householdId
                        && r.Id == restoreId
                        && r.Status == ArchiveRestoreStatus.Running
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(r => r.RecipesTotal, total)
                                .SetProperty(r => r.RecipesDone, done),
                        cancellationToken
                    ),
            cancellationToken
        ) == 1;

    public async Task<bool> MarkDoneAsync(
        Guid householdId,
        Guid restoreId,
        ArchiveRestoreSummary summary,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .ArchiveRestores.Where(r =>
                        r.HouseholdId == householdId
                        && r.Id == restoreId
                        && r.Status == ArchiveRestoreStatus.Running
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(r => r.Status, ArchiveRestoreStatus.Done)
                                .SetProperty(r => r.BlobId, (Guid?)null)
                                .SetProperty(r => r.FinishedAt, at)
                                .SetProperty(r => r.Summary, ArchiveRestoreMapping.Write(summary)),
                        cancellationToken
                    ),
            cancellationToken
        ) == 1;

    public async Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid restoreId,
        ArchiveProblem failure,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .ArchiveRestores.Where(r =>
                        r.HouseholdId == householdId && r.Id == restoreId && Open.Contains(r.Status)
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(r => r.Status, ArchiveRestoreStatus.Failed)
                                .SetProperty(r => r.BlobId, (Guid?)null)
                                .SetProperty(r => r.FinishedAt, at)
                                .SetProperty(r => r.Failure, (ArchiveProblem?)failure),
                        cancellationToken
                    ),
            cancellationToken
        ) == 1;
}
