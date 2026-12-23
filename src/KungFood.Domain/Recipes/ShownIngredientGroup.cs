namespace KungFood.Domain.Recipes;

/// <summary>A group of ingredient lines as the recipe page shows them.</summary>
public sealed record ShownIngredientGroup(string? Name, IReadOnlyList<ShownIngredientLine> Lines);
