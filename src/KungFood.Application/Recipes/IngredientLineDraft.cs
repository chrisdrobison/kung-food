namespace KungFood.Application.Recipes;

/// <param name="Text">The original text, kept as given.</param>
/// <param name="Numerator">The quantity's numerator; null with no <paramref name="Denominator"/> when there is no quantity.</param>
/// <param name="Denominator">The quantity's denominator.</param>
/// <param name="NumeratorTo">The numerator of the upper bound of a range such as 1-2; null with no <paramref name="DenominatorTo"/> for a single amount.</param>
/// <param name="DenominatorTo">The denominator of the upper bound.</param>
/// <param name="Unit">A Kitchen unit code such as <c>cup</c>.</param>
/// <param name="Id">On an update, the id of an existing line of the recipe to keep; null for a new line.</param>
/// <param name="SubRecipeId">The recipe of the household this line uses, or null.</param>
/// <param name="Ref">A name for this line in this request, so a step's link can point at a line that has no id yet. Unique within the request.</param>
public sealed record IngredientLineDraft(
    string? Text,
    long? Numerator,
    long? Denominator,
    string? Unit,
    string? Food,
    string? Note,
    long? NumeratorTo = null,
    long? DenominatorTo = null,
    Guid? Id = null,
    string? Ref = null,
    Guid? SubRecipeId = null
);
