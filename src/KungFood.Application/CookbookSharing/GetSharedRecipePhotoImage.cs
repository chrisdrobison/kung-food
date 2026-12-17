using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>Reads one variant of the photo of a recipe of a shared cookbook, by its fixed token such as <c>640.avif</c>.</summary>
public sealed record GetSharedRecipePhotoImage(
    Caller Caller,
    Guid CookbookId,
    Guid RecipeId,
    string Variant
) : IHouseholdScoped;
