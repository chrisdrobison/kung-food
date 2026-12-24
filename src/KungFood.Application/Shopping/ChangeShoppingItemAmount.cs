using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Sets the amount of an item as the parts of one exact fraction or of a range; no part at all puts the sum back.</summary>
public sealed record ChangeShoppingItemAmount(
    Caller Caller,
    Guid ItemId,
    long? Numerator,
    long? Denominator,
    long? ToNumerator,
    long? ToDenominator,
    string? Unit
) : IHouseholdScoped;
