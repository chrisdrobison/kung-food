namespace KungFood.Domain.Recipes;

/// <summary>A named section of ingredients, or the one unnamed group of a recipe with no sections.</summary>
public sealed record IngredientGroup(Guid Id, string? Name, IReadOnlyList<IngredientLine> Lines);
