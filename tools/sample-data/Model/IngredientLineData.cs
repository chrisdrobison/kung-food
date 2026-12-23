namespace KungFood.SampleData.Model;

/// <summary>An ingredient line; steps link to it by <see cref="Ref"/>, or by its food when it has none.</summary>
public sealed record IngredientLineData(
    string Text,
    string? Quantity,
    string? QuantityTo,
    string? Unit,
    string? Food,
    string? Note,
    string? Ref
);
