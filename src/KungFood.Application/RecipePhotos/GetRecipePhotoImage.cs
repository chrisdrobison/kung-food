using KungFood.Domain.Households;

namespace KungFood.Application.RecipePhotos;

/// <summary>Reads one variant of the photo of the caller's recipe by its fixed token, such as <c>640.avif</c>. The original is never read.</summary>
public sealed record GetRecipePhotoImage(Caller Caller, Guid RecipeId, string Variant)
    : IHouseholdScoped;
