using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The state to set on a stock.</summary>
/// <param name="State">Have, low or out. Required.</param>
public sealed record PantryStockStateChange([property: JsonRequired] StockState State);
