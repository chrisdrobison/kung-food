namespace KungFood.Contracts;

/// <summary>A section of a cookbook.</summary>
/// <param name="Id">The section's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="RecipeIds">Its recipes, first to last. Each is also in the cookbook's recipes.</param>
public sealed record CookbookSectionItem(Guid Id, string Name, IReadOnlyList<Guid> RecipeIds);
