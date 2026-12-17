using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a stock holds, or is proposed to hold.</summary>
/// <param name="State">Have, low or out.</param>
/// <param name="Amount">The exact amount, left out when none is kept.</param>
/// <param name="UseBy">The day it should be used by, left out when there is none or the stock is out.</param>
public sealed record PantryStockValuesDetail(
    StockState State,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        PantryAmount? Amount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? UseBy = null
);
