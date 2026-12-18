namespace KungFood.Contracts;

/// <param name="Id">The id of a line of this recipe, in any of its groups, to keep it. Omitted for a new line.</param>
/// <param name="Text">The original text, such as "1 1/2 cups flour, sifted". It is kept as given and returned unchanged.</param>
/// <param name="Quantity">The exact amount, or the lower bound of a range. Omitted when the line has none.</param>
/// <param name="QuantityTo">The upper bound when the amount is a range such as 1-2, with <c>quantity</c> as the lower bound. Needs a quantity and may not be below it.</param>
/// <param name="Unit">A unit code such as cup, tbsp or g. Needs a quantity.</param>
/// <param name="Food">The food as plain text, such as flour.</param>
/// <param name="Note">A preparation note, such as sifted.</param>
/// <param name="Ref">A name for this line in this request, unique within it, so a step's link can point at the line by <c>lineRef</c> before it has an id.</param>
/// <param name="SubRecipeId">The id of a recipe of this household that the line uses, such as the recipe for a batch of pizza dough. It may not be this recipe, nor one that uses this recipe.</param>
public sealed record UpdatedIngredientLine(
    Guid? Id,
    string? Text,
    Fraction? Quantity,
    string? Unit,
    string? Food,
    string? Note,
    Fraction? QuantityTo,
    string? Ref = null,
    Guid? SubRecipeId = null
);
