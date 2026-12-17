namespace KungFood.Contracts;

/// <summary>A section in a cookbook's order.</summary>
/// <param name="Id">The section's id.</param>
/// <param name="RecipeIds">The recipes it is to hold, first to last.</param>
public sealed record CookbookOrderSection(Guid Id, IReadOnlyList<Guid> RecipeIds);
