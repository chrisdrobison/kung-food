using KungFood.Domain.Households;
using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>
/// Puts a catalogue food in a location in a state. The optional amount is an exact fraction and a unit code; a count has no unit.
/// </summary>
public sealed record StockPantryFood(
    Caller Caller,
    Guid LocationId,
    string? FoodId,
    StockState State,
    long? AmountNumerator,
    long? AmountDenominator,
    string? AmountUnit
) : IHouseholdScoped;
