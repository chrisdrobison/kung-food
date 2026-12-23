using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A food or an own item in a location.</summary>
/// <param name="Id">The stock's id.</param>
/// <param name="Name">An own item's name, or the food's name in the catalogue, or its id when the catalogue no longer has it.</param>
/// <param name="State">Have, low or out.</param>
/// <param name="FoodId">The catalogue food's id, such as `peas`; left out for an own item.</param>
/// <param name="Amount">The exact amount, left out when the household did not give one.</param>
/// <param name="UseBy">The day it should be used by, left out when there is none. Only a stock that is have or low has one.</param>
public sealed record PantryStockDetail(
    Guid Id,
    string Name,
    StockState State,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FoodId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        PantryAmount? Amount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? UseBy = null
);
