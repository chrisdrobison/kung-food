using KungFood.Domain.Cookbooks;

namespace KungFood.Interactors.Archives;

/// <summary>A cookbook as the archive holds it: its recipes in the archive's order, the names of its sections as typed, and its colour and chosen cover when the archive has them.</summary>
internal sealed record ArchivedCookbook(
    string Name,
    string? Description,
    List<ArchivedCookbookRecipe> Recipes,
    List<string> Sections,
    CookbookColour? Colour,
    Guid? CoverRecipeId
);
