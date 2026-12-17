using KungFood.Domain.Recipes;

namespace KungFood.Application.PublicCookbooks;

/// <summary>What a public cookbook page shows: its name, description and recipes in order, each with its photo only when that is ready.</summary>
public sealed record PublicCookbookPage(
    string Name,
    string? Description,
    IReadOnlyList<RecipeListing> Recipes
);
