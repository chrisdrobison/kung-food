using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Imports;

internal sealed class ImportRepository(KungFoodDbContext db) : IImportRepository
{
    public Task AddAsync(
        Guid householdId,
        Domain.Imports.Import import,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
            {
                db.Imports.Add(import.ToRow(householdId));
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<Domain.Imports.Import?> FindAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Imports.AsNoTracking()
                        .Where(i => i.HouseholdId == householdId && i.Id == importId)
                        .FirstOrDefaultAsync(cancellationToken),
                cancellationToken
            )
        )?.ToDomain();

    public async Task<Domain.Imports.Import?> FindByRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Imports.AsNoTracking()
                        .Where(i =>
                            i.HouseholdId == householdId
                            && i.RecipeId == recipeId
                            && i.Status == ImportStatus.Saved
                        )
                        .FirstOrDefaultAsync(cancellationToken),
                cancellationToken
            )
        )?.ToDomain();

    public async Task<bool> MarkFetchedAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Queued
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.Status, ImportStatus.Fetched)
                                .SetProperty(i => i.SnapshotBlobId, snapshot.Blob.Value)
                                .SetProperty(
                                    i => i.SnapshotFinalUrl,
                                    snapshot.FinalUrl?.AbsoluteUri
                                )
                                .SetProperty(i => i.SnapshotFetchedAt, snapshot.FetchedAt)
                                .SetProperty(i => i.SnapshotSha256, snapshot.Sha256)
                                .SetProperty(i => i.SnapshotContentType, snapshot.ContentType)
                                .SetProperty(i => i.SnapshotSize, snapshot.Size)
                                .SetProperty(i => i.SnapshotCharset, snapshot.Charset),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkDraftedAsync(
        Guid householdId,
        Guid importId,
        ImportDraft draft,
        CancellationToken cancellationToken = default
    )
    {
        var json = ImportDraftSnapshots.Write(draft);
        return await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Imports.Where(i =>
                            i.HouseholdId == householdId
                            && i.Id == importId
                            && (
                                i.Status == ImportStatus.Fetched || i.Status == ImportStatus.Drafted
                            )
                        )
                        .ExecuteUpdateAsync(
                            set =>
                                set.SetProperty(i => i.Status, ImportStatus.Drafted)
                                    .SetProperty(i => i.Failure, (ImportFailure?)null)
                                    .SetProperty(i => i.Draft, json),
                            cancellationToken
                        ),
                cancellationToken
            ) > 0;
    }

    public async Task<bool> MarkSavedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Drafted
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.Status, ImportStatus.Saved)
                                .SetProperty(i => i.RecipeId, recipeId),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkRecipeDeletedAsync(
        Guid householdId,
        Guid importId,
        Guid recipeDeletedBy,
        DateTimeOffset recipeDeletedAt,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Saved
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.Status, ImportStatus.RecipeDeleted)
                                .SetProperty(i => i.RecipeId, (Guid?)null)
                                .SetProperty(i => i.Draft, (string?)null)
                                .SetProperty(i => i.SnapshotBlobId, (Guid?)null)
                                .SetProperty(i => i.SnapshotFinalUrl, (string?)null)
                                .SetProperty(i => i.SnapshotFetchedAt, (DateTimeOffset?)null)
                                .SetProperty(i => i.SnapshotSha256, (string?)null)
                                .SetProperty(i => i.SnapshotContentType, (string?)null)
                                .SetProperty(i => i.SnapshotSize, (long?)null)
                                .SetProperty(i => i.SnapshotCharset, (string?)null)
                                .SetProperty(i => i.RecipeDeletedAt, recipeDeletedAt)
                                .SetProperty(i => i.RecipeDeletedBy, recipeDeletedBy),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid importId,
        ImportFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status != ImportStatus.Failed
                        && i.Status != ImportStatus.Saved
                        && i.Status != ImportStatus.RecipeDeleted
                        && i.Status != ImportStatus.Discarded
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.Status, ImportStatus.Failed)
                                .SetProperty(i => i.Failure, failure)
                                .SetProperty(i => i.Draft, (string?)null),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkNeedsChoiceAsync(
        Guid householdId,
        Guid importId,
        PageSnapshot snapshot,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Queued
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.Status, ImportStatus.NeedsChoice)
                                .SetProperty(i => i.SnapshotBlobId, snapshot.Blob.Value)
                                .SetProperty(
                                    i => i.SnapshotFinalUrl,
                                    snapshot.FinalUrl?.AbsoluteUri
                                )
                                .SetProperty(i => i.SnapshotFetchedAt, snapshot.FetchedAt)
                                .SetProperty(i => i.SnapshotSha256, snapshot.Sha256)
                                .SetProperty(i => i.SnapshotContentType, snapshot.ContentType)
                                .SetProperty(i => i.SnapshotSize, snapshot.Size)
                                .SetProperty(i => i.SnapshotCharset, snapshot.Charset),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<IReadOnlyList<Domain.Imports.Import>> ListChildrenAsync(
        Guid householdId,
        Guid parentId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.InHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Imports.AsNoTracking()
                            .Where(i => i.HouseholdId == householdId && i.ParentId == parentId)
                            .OrderBy(i => i.PartIndex)
                            .ThenBy(i => i.StartedAt)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(row => row.ToDomain()),
        ];

    public async Task<IReadOnlyList<Domain.Imports.Import>> ListOpenAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.InHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Imports.AsNoTracking()
                            .Where(i =>
                                i.HouseholdId == householdId
                                && i.Status != ImportStatus.Saved
                                && i.Status != ImportStatus.RecipeDeleted
                                && i.Status != ImportStatus.Discarded
                            )
                            .OrderByDescending(i => i.StartedAt)
                            .ThenByDescending(i => i.Id)
                            .Take(limit)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(row => row.ToDomain()),
        ];

    public async Task<bool> MarkDiscardedAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && (
                            i.Status == ImportStatus.NeedsChoice
                            || i.Status == ImportStatus.Drafted
                            || i.Status == ImportStatus.Failed
                        )
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.Status, ImportStatus.Discarded)
                                .SetProperty(i => i.Draft, (string?)null)
                                .SetProperty(i => i.SnapshotBlobId, (Guid?)null)
                                .SetProperty(i => i.SnapshotFinalUrl, (string?)null)
                                .SetProperty(i => i.SnapshotFetchedAt, (DateTimeOffset?)null)
                                .SetProperty(i => i.SnapshotSha256, (string?)null)
                                .SetProperty(i => i.SnapshotContentType, (string?)null)
                                .SetProperty(i => i.SnapshotSize, (long?)null)
                                .SetProperty(i => i.SnapshotCharset, (string?)null),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkImageFetchingAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Drafted
                        && i.ImageState == null
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(i => i.ImageState, ImportImageState.Fetching),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkImageKeptAsync(
        Guid householdId,
        Guid importId,
        ImportImage image,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Drafted
                        && i.ImageState == ImportImageState.Fetching
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.ImageState, ImportImageState.Kept)
                                .SetProperty(i => i.ImageFailure, (ImportImageFailure?)null)
                                .SetProperty(
                                    i => i.ImageOriginalBlobId,
                                    image.Original!.Value.Value
                                )
                                .SetProperty(i => i.ImagePreviewBlobId, image.Preview!.Value.Value)
                                .SetProperty(i => i.ImageFormat, image.Format)
                                .SetProperty(i => i.ImageWidth, image.Width)
                                .SetProperty(i => i.ImageHeight, image.Height),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> MarkImageFailedAsync(
        Guid householdId,
        Guid importId,
        ImportImageFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Imports.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == importId
                        && i.Status == ImportStatus.Drafted
                        && i.ImageState == ImportImageState.Fetching
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.ImageState, ImportImageState.Failed)
                                .SetProperty(i => i.ImageFailure, (ImportImageFailure?)failure),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<ImportImage?> TakeImageAsync(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            async () =>
            {
                var row = await db
                    .Imports.AsNoTracking()
                    .Where(i => i.HouseholdId == householdId && i.Id == importId)
                    .FirstOrDefaultAsync(cancellationToken);
                if (row?.ImageState is null)
                    return null;

                await db
                    .Imports.Where(i => i.HouseholdId == householdId && i.Id == importId)
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.ImageState, (ImportImageState?)null)
                                .SetProperty(i => i.ImageFailure, (ImportImageFailure?)null)
                                .SetProperty(i => i.ImageOriginalBlobId, (Guid?)null)
                                .SetProperty(i => i.ImagePreviewBlobId, (Guid?)null)
                                .SetProperty(i => i.ImageFormat, (ImageFormat?)null)
                                .SetProperty(i => i.ImageWidth, (int?)null)
                                .SetProperty(i => i.ImageHeight, (int?)null),
                        cancellationToken
                    );
                return row.ToDomain().Image;
            },
            cancellationToken
        );
}
