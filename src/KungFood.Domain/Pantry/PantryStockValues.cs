using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>What a stock holds that a change can set: its state, its exact amount if kept, and its use-by day.</summary>
public sealed record PantryStockValues(StockState State, Quantity? Amount, DateOnly? UseBy);
