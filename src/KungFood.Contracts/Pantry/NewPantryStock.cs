using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A food or an own item to put in a location. Exactly one of `foodId` and `name` is given.</summary>
/// <param name="State">Have, low or out. Required.</param>
/// <param name="FoodId">The catalogue food's id, as the foods search gives it.</param>
/// <param name="Amount">An exact amount, optional.</param>
/// <param name="Name">An own item's name, 1 to 100 characters. A name that is exactly a catalogue food's is that food.</param>
public sealed record NewPantryStock(
    [property: JsonRequired] StockState State,
    string? FoodId = null,
    PantryAmount? Amount = null,
    string? Name = null
);
