namespace KungFood.Domain.Imports;

/// <summary>A model's answers for the ingredient lines it was asked about, each by the index it was sent with.</summary>
public sealed record IngredientLinesAnswer(IReadOnlyList<IngredientLineAnswer>? Lines);
