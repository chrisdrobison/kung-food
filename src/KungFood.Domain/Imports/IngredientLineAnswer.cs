namespace KungFood.Domain.Imports;

/// <summary>How a model split one line it was asked about. Amounts are text copied from the line; the Kitchen engine turns them into numbers.</summary>
public sealed record IngredientLineAnswer(
    int Index,
    string? Amount,
    string? AmountTo,
    string? Unit,
    string? Food,
    string? Note
);
