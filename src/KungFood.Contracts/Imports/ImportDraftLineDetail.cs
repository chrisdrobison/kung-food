namespace KungFood.Contracts;

/// <summary>An ingredient line of a draft, shaped like <see cref="NewIngredientLine"/> so a reviewed line can be sent to the recipe endpoints unchanged.</summary>
/// <param name="Text">The page's line exactly as written.</param>
/// <param name="Quantity">The exact amount, or the lower bound of a range. Null when the line has none or could not be read.</param>
/// <param name="Unit">A unit code such as cup, tbsp or g. Null when there is no quantity or no unit.</param>
/// <param name="Food">The food as plain text. Null when the line could not be read.</param>
/// <param name="Note">A preparation note, or null.</param>
/// <param name="QuantityTo">The upper bound when the amount is a range, otherwise null.</param>
/// <param name="Unsure">True when neither the parser nor a model could read the line. Then only <c>text</c> is set.</param>
/// <param name="Doubtful">True when the parser read the line but it still looks read wrongly: a number in the food, a leading x or ×, or a number in the line and no quantity. The line is saved as it stands; the member is asked to check it.</param>
/// <param name="SuggestedByAi">True when the parser could not read the line and a model did, and its answer passed the checks (every number and the food are in the text). The member must confirm it.</param>
public sealed record ImportDraftLineDetail(
    string Text,
    Fraction? Quantity,
    string? Unit,
    string? Food,
    string? Note,
    Fraction? QuantityTo,
    bool Unsure,
    bool SuggestedByAi,
    bool Doubtful
);
