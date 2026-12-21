namespace KungFood.Domain.Imports;

/// <summary>Ingredient lines a model copied from under one heading. The heading is null for lines under none.</summary>
public sealed record PageGapsIngredientGroup(string? Heading, IReadOnlyList<string>? Lines);
