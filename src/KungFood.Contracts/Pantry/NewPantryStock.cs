using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A food to put in a location.</summary>
/// <param name="FoodId">The catalogue food's id, as the foods search gives it.</param>
/// <param name="State">Have, low or out. Required.</param>
/// <param name="Amount">An exact amount, optional.</param>
public sealed record NewPantryStock(
    string? FoodId,
    [property: JsonRequired] StockState State,
    PantryAmount? Amount = null
);
