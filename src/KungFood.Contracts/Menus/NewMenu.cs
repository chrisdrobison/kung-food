using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A menu to make.</summary>
/// <param name="Name">1 to 80 characters once trimmed. It need not be unique.</param>
/// <param name="Date">The day, <c>yyyy-MM-dd</c>. Any date, past ones included.</param>
/// <param name="ServeTime">When the menu is served, <c>HH:mm</c> on the household's own clock. There is no time zone.</param>
public sealed record NewMenu(
    string Name,
    DateOnly Date,
    [property: JsonConverter(typeof(ServeTimeConverter))] TimeOnly ServeTime
);
