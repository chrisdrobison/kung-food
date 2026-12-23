namespace KungFood.Domain.Recipes;

/// <summary>
/// An ingredient line as the recipe page shows it. <paramref name="Amount"/> is empty when the page shows none;
/// <paramref name="Estimate"/> is true when it is a weight from average weights.
/// </summary>
public sealed record ShownIngredientLine(
    Guid Id,
    string Amount,
    string Label,
    bool Estimate,
    IngredientRemark Remark
);
