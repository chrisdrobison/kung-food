using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>
/// Recipe photos held in memory. A photo reads as absent once its recipe is gone, as the database's cascade makes it, and
/// replacing a photo for a recipe that does not exist throws, as its foreign key does.
/// </summary>
public sealed class InMemoryRecipePhotoRepository(IRecipeRepository recipes)
    : IRecipePhotoRepository
{
    private readonly object _lock = new();
    private readonly Dictionary<(Guid Household, Guid Recipe), RecipePhoto> _kept = [];

    public async Task<RecipePhoto?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    )
    {
        if (!await recipes.ExistsAsync(householdId, recipeId, cancellationToken))
            return null;

        lock (_lock)
            return _kept.GetValueOrDefault((householdId, recipeId));
    }

    public async Task<IReadOnlyList<RecipePhoto>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        List<RecipePhoto> listed;
        lock (_lock)
            listed = [.. _kept.Where(k => k.Key.Household == householdId).Select(k => k.Value)];

        List<RecipePhoto> present = [];
        foreach (var photo in listed)
            if (await recipes.ExistsAsync(householdId, photo.RecipeId, cancellationToken))
                present.Add(photo);
        return present;
    }

    public async Task<RecipePhoto?> ReplaceAsync(
        Guid householdId,
        RecipePhoto photo,
        CancellationToken cancellationToken = default
    )
    {
        if (!await recipes.ExistsAsync(householdId, photo.RecipeId, cancellationToken))
            throw new InvalidOperationException("The recipe does not exist.");

        lock (_lock)
        {
            var previous = _kept.GetValueOrDefault((householdId, photo.RecipeId));
            _kept[(householdId, photo.RecipeId)] = photo;
            return previous;
        }
    }

    public Task<RecipePhoto?> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept.Remove((householdId, recipeId), out var removed) ? removed : null
            );
    }

    public Task<bool> MarkReadyAsync(
        Guid householdId,
        Guid photoId,
        string placeholder,
        IReadOnlyList<PhotoVariant> variants,
        CancellationToken cancellationToken = default
    ) =>
        Update(householdId, photoId, p =>
            p with
            {
                State = RecipePhotoState.Ready,
                Placeholder = placeholder,
                Variants = variants,
                Failure = null,
            }
        );

    public Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid photoId,
        RecipePhotoFailure failure,
        CancellationToken cancellationToken = default
    ) =>
        Update(householdId, photoId, p =>
            p with
            {
                State = RecipePhotoState.Failed,
                Failure = failure,
            }
        );

    private Task<bool> Update(Guid householdId, Guid photoId, Func<RecipePhoto, RecipePhoto> change)
    {
        lock (_lock)
        {
            var found = _kept
                .Where(k =>
                    k.Key.Household == householdId
                    && k.Value.Id == photoId
                    && k.Value.State == RecipePhotoState.Processing
                )
                .Select(k => (KeyValuePair<(Guid, Guid), RecipePhoto>?)k)
                .FirstOrDefault();
            if (found is not { } entry)
                return Task.FromResult(false);

            _kept[entry.Key] = change(entry.Value);
            return Task.FromResult(true);
        }
    }
}
