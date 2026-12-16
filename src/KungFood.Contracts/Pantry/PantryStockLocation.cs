using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The location to move a stock to.</summary>
/// <param name="LocationId">A location of the household that does not hold the stock's food yet. Required.</param>
public sealed record PantryStockLocation([property: JsonRequired] Guid LocationId);
