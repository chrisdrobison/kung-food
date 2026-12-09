using KungFood.Domain.RecipePhotos;

namespace KungFood.Repositories;

/// <summary>Where recipes' photos are kept, one per recipe. A photo of another household reads as absent.</summary>
public interface IRecipePhotoRepository
{
    /// <summary>The recipe's photo, or null when it has none or the household has no such recipe.</summary>
    Task<RecipePhoto?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every photo of the household's recipes.</summary>
    Task<IReadOnlyList<RecipePhoto>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Keeps <paramref name="photo"/> as its recipe's photo and returns the photo it replaced, or null when there was none. Nothing
    /// changes and an exception is thrown when the household has no such recipe.
    /// </summary>
    Task<RecipePhoto?> ReplaceAsync(
        Guid householdId,
        RecipePhoto photo,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the recipe's photo and returns it, or returns null when there was none.</summary>
    Task<RecipePhoto?> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Records the variants and placeholder of a photo still processing and makes it ready. False, with nothing changed, when the photo
    /// was replaced or removed or is not processing.
    /// </summary>
    Task<bool> MarkReadyAsync(
        Guid householdId,
        Guid photoId,
        string placeholder,
        IReadOnlyList<PhotoVariant> variants,
        CancellationToken cancellationToken = default
    );

    /// <summary>Records why a photo still processing could not be made. False, with nothing changed, when the photo was replaced or removed or is not processing.</summary>
    Task<bool> MarkFailedAsync(
        Guid householdId,
        Guid photoId,
        RecipePhotoFailure failure,
        CancellationToken cancellationToken = default
    );
}
