using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.CookbookSharing;

/// <summary>A cookbook shared with a household, with its recipes in order as <see cref="SharedRecipe.HideListingPrivateParts"/> shows them, and its sections, empty ones too.</summary>
public sealed record SharedCookbookContents(
    Guid Id,
    string Name,
    string? Description,
    string HouseholdName,
    CookbookShareRole Role,
    IReadOnlyList<RecipeListing> Recipes,
    IReadOnlyList<CookbookSection> Sections
);
