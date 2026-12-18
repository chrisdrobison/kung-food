using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What one ingredient line added to an item.</summary>
/// <param name="Id">The contribution's id.</param>
/// <param name="LineText">The ingredient line's original text.</param>
/// <param name="Scale">The factor the line's amount was multiplied by when it was added, exact (for a linked recipe's line, the recipe's scale times the link's factor); 1 for an item added by hand.</param>
/// <param name="RecipeId">The recipe it came from. Absent for an item added by hand.</param>
/// <param name="RecipeTitle">The recipe's title when it was added. Absent for an item added by hand.</param>
/// <param name="Quantity">The exact amount to buy, already multiplied by the scale, or the lower bound of a range. Absent when the line has no amount.</param>
/// <param name="QuantityTo">The upper bound when the amount is a range, otherwise absent.</param>
/// <param name="Unit">The unit code. Absent for a count or when the line has no amount.</param>
public sealed record ShoppingContributionDetail(
    Guid Id,
    string LineText,
    Fraction Scale,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? RecipeId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? RecipeTitle = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Fraction? Quantity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Fraction? QuantityTo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Unit = null
);
