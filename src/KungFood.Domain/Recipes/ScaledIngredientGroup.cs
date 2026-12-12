namespace KungFood.Domain.Recipes;

public sealed record ScaledIngredientGroup(string? Name, IReadOnlyList<ScaledIngredientLine> Lines);
