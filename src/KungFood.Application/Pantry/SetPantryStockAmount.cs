using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Sets the exact amount of a stock, or clears it when no numerator, denominator and unit are given.</summary>
public sealed record SetPantryStockAmount(
    Caller Caller,
    Guid StockId,
    long? AmountNumerator,
    long? AmountDenominator,
    string? AmountUnit
) : IHouseholdScoped;
