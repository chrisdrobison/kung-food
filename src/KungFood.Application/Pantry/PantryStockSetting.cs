using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>The state, exact amount (none when no numerator, denominator and unit are given) and use-by day to set on one stock.</summary>
public sealed record PantryStockSetting(
    Guid StockId,
    StockState State,
    long? AmountNumerator,
    long? AmountDenominator,
    string? AmountUnit,
    DateOnly? UseBy
);
