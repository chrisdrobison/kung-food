namespace KungFood.Contracts;

/// <summary>Stocks to set, in one change.</summary>
/// <param name="Entries">1 to 100 entries; a stock at most once.</param>
public sealed record PantryStockUpdates(IReadOnlyList<PantryStockUpdate>? Entries);
