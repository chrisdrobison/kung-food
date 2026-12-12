namespace KungFood.Domain.Recipes;

/// <summary>An ingredient line at a scale. <paramref name="Amount"/> is empty for a line with no amount; <paramref name="Estimate"/> is true when it is a weight from average weights.</summary>
public sealed record ScaledIngredientLine(
    Guid Id,
    string Amount,
    string Label,
    bool Estimate,
    string Text
);
