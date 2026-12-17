using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The state, amount and use-by day to set on one stock; each replaces what the stock has.</summary>
/// <param name="StockId">The stock's id.</param>
/// <param name="State">Have, low or out. Required.</param>
/// <param name="Amount">An exact amount, or absent for none.</param>
/// <param name="UseBy">The day it should be used by, such as `2026-12-18`, or absent for none.</param>
public sealed record PantryStockUpdate(
    Guid StockId,
    [property: JsonRequired] StockState State,
    PantryAmount? Amount = null,
    DateOnly? UseBy = null
);
