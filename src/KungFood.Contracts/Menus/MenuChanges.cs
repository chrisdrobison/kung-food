using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a menu's name, day, serving time and people become. Its dishes stay.</summary>
/// <param name="Name">1 to 80 characters once trimmed.</param>
/// <param name="Date">The day, <c>yyyy-MM-dd</c>.</param>
/// <param name="ServeTime">When the menu is served, <c>HH:mm</c>.</param>
/// <param name="People">How many people it is for, 1 to 100. Omitted means none. A change from one number to another rescales each dish that served exactly the old number.</param>
public sealed record MenuChanges(
    string Name,
    DateOnly Date,
    [property: JsonConverter(typeof(ServeTimeConverter))] TimeOnly ServeTime,
    int? People = null
);
