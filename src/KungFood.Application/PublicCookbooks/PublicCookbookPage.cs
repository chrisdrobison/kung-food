using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;

namespace KungFood.Application.PublicCookbooks;

/// <summary>What a public cookbook page shows: its name, description and recipes in order, each with its photo only when that is ready. <paramref name="Sections"/> are those that hold a recipe; the recipes in none are the others.</summary>
/// <param name="CoverRecipeId">The recipe the cookbook's picture comes from; null when it holds none.</param>
public sealed record PublicCookbookPage(
    string Name,
    string? Description,
    IReadOnlyList<RecipeListing> Recipes,
    IReadOnlyList<PublicCookbookSection> Sections,
    CookbookColour Colour,
    Guid? CoverRecipeId
);
