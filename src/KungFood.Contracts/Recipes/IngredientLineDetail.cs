namespace KungFood.Contracts;

/// <param name="Id">The line's id.</param>
/// <param name="Text">The original text, exactly as it was given.</param>
/// <param name="Quantity">The exact amount, or the lower bound of a range, or null when there is none.</param>
/// <param name="QuantityTo">The upper bound when the amount is a range, otherwise null.</param>
/// <param name="Unit">The unit code, or null.</param>
/// <param name="Food">The food as plain text, or null.</param>
/// <param name="Note">The preparation note, or null.</param>
/// <param name="KnownFood">The catalogue food the line is about. Worked out when the recipe is read, never stored; null when the catalogue does not know the food, and in the lines of a history comparison.</param>
/// <param name="Weight">What the line's amount weighs by the household's own weights or USDA averages for the known food. Worked out when the recipe is read, never stored; null when the food is unknown, the line states a weight already, or no average fits the amount, and in the lines of a history comparison.</param>
/// <param name="SubRecipe">The recipe of the household the line uses, with its title now, or null. In the lines of a history comparison its title is empty.</param>
public sealed record IngredientLineDetail(
    Guid Id,
    string Text,
    Fraction? Quantity,
    string? Unit,
    string? Food,
    string? Note,
    Fraction? QuantityTo,
    KnownFoodDetail? KnownFood = null,
    IngredientWeightDetail? Weight = null,
    SubRecipeDetail? SubRecipe = null
);
