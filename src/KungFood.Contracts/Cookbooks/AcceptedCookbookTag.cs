namespace KungFood.Contracts;

/// <summary>A tag to put on recipes of a cookbook.</summary>
/// <param name="Label">The tag; a new one may be renamed before it is sent.</param>
/// <param name="RecipeIds">The recipes, each in the cookbook and not twice.</param>
public sealed record AcceptedCookbookTag(string? Label, IReadOnlyList<Guid>? RecipeIds);
