namespace KungFood.Contracts;

/// <summary>Recipes to put in one section of a cookbook.</summary>
/// <param name="SectionId">The id of a section the cookbook has, or null for a new section.</param>
/// <param name="Name">The section's name. For a section the cookbook has, the one it has; sent back, it is ignored.</param>
/// <param name="RecipeIds">The recipes, in the cookbook's order. Each is in the cookbook and in no section.</param>
public sealed record SuggestedCookbookSection(
    Guid? SectionId,
    string? Name,
    IReadOnlyList<Guid>? RecipeIds
);
