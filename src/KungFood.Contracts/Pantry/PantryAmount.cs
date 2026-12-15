using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An exact amount of a food kept in the pantry.</summary>
/// <param name="Quantity">The amount, an exact fraction above 0 with a numerator and a denominator of at most 1,000,000,000.</param>
/// <param name="Unit">The unit code, such as `cup`, `ml` or `kg`. Absent for a count.</param>
public sealed record PantryAmount(
    Fraction? Quantity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Unit = null
);
