namespace KungFood.Contracts;

/// <summary>The exact amount to set on a stock.</summary>
/// <param name="Amount">The amount, or absent to clear it.</param>
public sealed record PantryStockAmountChange(PantryAmount? Amount);
