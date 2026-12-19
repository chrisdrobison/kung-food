using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Blobs;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.Storage;
using KungFood.Repositories;

namespace KungFood.Interactors.RecipePhotos;

internal static class RecipePhotoImages
{
    /// <summary>One variant of a recipe's photo when the photo is ready, by its token such as <c>640.avif</c>.</summary>
    public static async Task<Result<Blob>> ReadAsync(
        Guid householdId,
        Guid recipeId,
        string variantToken,
        IRecipePhotoRepository photos,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        if (
            !PhotoVariantName.TryParse(variantToken, out var edge, out var format)
            || await photos.FindAsync(householdId, recipeId, cancellationToken)
                is not { State: RecipePhotoState.Ready } photo
            || photo.Variants.FirstOrDefault(v => v.Edge == edge && v.Format == format)
                is not { } variant
        )
            return Result.Fail<Blob>(new NoSuchRecipePhoto());

        return await blobs.ReadAsync(householdId, variant.Blob, cancellationToken) is { } blob
            ? Result.Ok(blob)
            : Result.Fail<Blob>(new NoSuchRecipePhoto());
    }
}
