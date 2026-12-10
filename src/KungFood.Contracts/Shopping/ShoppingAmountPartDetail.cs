using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An exact amount of one dimension.</summary>
/// <param name="Quantity">The amount, or the lower bound of a range, exact.</param>
/// <param name="QuantityTo">The upper bound when the amount is a range, otherwise absent.</param>
/// <param name="Unit">The unit code, such as `cup`, `ml` or `g`. Absent for a count.</param>
public sealed record ShoppingAmountPartDetail(
    Fraction Quantity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Fraction? QuantityTo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Unit = null
);
