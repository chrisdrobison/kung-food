using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.RecipePhotos;

internal sealed class RecipePhotoRepository(KungFoodDbContext db) : IRecipePhotoRepository
{
    public async Task<Domain.RecipePhotos.RecipePhoto?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .RecipePhotos.AsNoTracking()
                        .FirstOrDefaultAsync(
                            p => p.HouseholdId == householdId && p.RecipeId == recipeId,
                            cancellationToken
                        ),
                cancellationToken
            )
        )?.ToDomain();

    public async Task<IReadOnlyList<Domain.RecipePhotos.RecipePhoto>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .RecipePhotos.AsNoTracking()
                            .Where(p => p.HouseholdId == householdId)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(p => p.ToDomain()),
        ];

    public async Task<Domain.RecipePhotos.RecipePhoto?> ReplaceAsync(
        Guid householdId,
        Domain.RecipePhotos.RecipePhoto photo,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdTransactionAsync(
                householdId,
                async () =>
                {
                    var previous = await db
                        .RecipePhotos.AsNoTracking()
                        .FirstOrDefaultAsync(
                            p => p.HouseholdId == householdId && p.RecipeId == photo.RecipeId,
                            cancellationToken
                        );
                    if (previous is not null)
                        await db
                            .RecipePhotos.Where(p =>
                                p.HouseholdId == householdId && p.RecipeId == photo.RecipeId
                            )
                            .ExecuteDeleteAsync(cancellationToken);

                    // The rows share a key, so an earlier row this context saved must not stay tracked beside the new one.
                    foreach (
                        var tracked in db
                            .ChangeTracker.Entries<RecipePhoto>()
                            .Where(e =>
                                e.Entity.HouseholdId == householdId
                                && e.Entity.RecipeId == photo.RecipeId
                            )
                            .ToList()
                    )
                        tracked.State = EntityState.Detached;

                    var row = photo.ToRow(householdId);
                    db.RecipePhotos.Add(row);
                    await db.SaveChangesAsync(cancellationToken);
                    db.Entry(row).State = EntityState.Detached;
                    return previous;
                },
                cancellationToken
            )
        )?.ToDomain();

    public async Task<Domain.RecipePhotos.RecipePhoto?> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.RunInHouseholdAsync(
                householdId,
                async () =>
                {
                    var existing = await db
                        .RecipePhotos.AsNoTracking()
                        .FirstOrDefaultAsync(
                            p => p.HouseholdId == householdId && p.RecipeId == recipeId,
                            cancellationToken
                        );
                    if (existing is null)
                        return null;

                    var removed = await db
                        .RecipePhotos.Where(p =>
                            p.HouseholdId == householdId && p.Id == existing.Id
                        )
                        .ExecuteDeleteAsync(cancellationToken);
                    return removed > 0 ? existing : null;
                },
                cancellationToken
            )
        )?.ToDomain();

    public async Task<bool> MarkReadyAsync(
        Guid householdId,
        Guid photoId,
        string placeholder,
        IReadOnlyList<PhotoVariant> variants,
        CancellationToken cancellationToken = default
    )
    {
        var json = RecipePhotoMapping.WriteVariants(variants);
        return await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .RecipePhotos.Where(p =>
                            p.HouseholdId == householdId
                            && p.Id == photoId
                            && p.State == RecipePhotoState.Processing
                        )
                        .ExecuteUpdateAsync(
                            set =>
                                set.SetProperty(p => p.State, RecipePhotoState.Ready)
                                    .SetProperty(p => p.Failure, (RecipePhotoFailure?)null)
                                    .SetProperty(p => p.Placeholder, placeholder)
                                    .SetProperty(p => p.Variants, json),
                            cancellationToken
                        ),
                cancellationToken
            ) > 0;
    }

    public async Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid photoId,
        RecipePhotoFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .RecipePhotos.Where(p =>
                        p.HouseholdId == householdId
                        && p.Id == photoId
                        && p.State == RecipePhotoState.Processing
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(p => p.State, RecipePhotoState.Failed)
                                .SetProperty(p => p.Failure, (RecipePhotoFailure?)failure),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;
}
