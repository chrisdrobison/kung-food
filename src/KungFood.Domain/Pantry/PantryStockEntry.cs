using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>The state, amount and use-by day to set on one stock; each replaces what the stock has.</summary>
public sealed record PantryStockEntry(
    Guid StockId,
    StockState State,
    Quantity? Amount,
    DateOnly? UseBy
);
