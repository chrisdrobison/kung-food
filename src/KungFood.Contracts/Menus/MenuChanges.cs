using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a menu's name, day and serving time become. Its dishes stay.</summary>
/// <param name="Name">1 to 80 characters once trimmed.</param>
/// <param name="Date">The day, <c>yyyy-MM-dd</c>.</param>
/// <param name="ServeTime">When the menu is served, <c>HH:mm</c>.</param>
public sealed record MenuChanges(
    string Name,
    DateOnly Date,
    [property: JsonConverter(typeof(ServeTimeConverter))] TimeOnly ServeTime
);
