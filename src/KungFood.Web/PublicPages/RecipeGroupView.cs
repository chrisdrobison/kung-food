namespace KungFood.Web.PublicPages;

/// <summary>A group of ingredient lines or steps; <paramref name="Name"/> is null for a recipe with no sections.</summary>
public sealed record RecipeGroupView(string? Name, IReadOnlyList<string> Items);
