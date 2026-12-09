using KungFood.Domain.Households;

namespace KungFood.Application.RecipePhotos;

/// <summary>
/// Makes <paramref name="Content"/> the photo of the caller's recipe, replacing the one it has. The picture is judged by its bytes; the
/// original is kept and the variants are made in the background.
/// </summary>
public sealed record AddRecipePhoto(Caller Caller, Guid RecipeId, byte[] Content)
    : IHouseholdScoped;
