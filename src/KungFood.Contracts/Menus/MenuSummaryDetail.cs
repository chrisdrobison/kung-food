using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A menu as a list shows it.</summary>
/// <param name="Id">The menu's id.</param>
/// <param name="Name">The menu's name.</param>
/// <param name="Date">The day, <c>yyyy-MM-dd</c>.</param>
/// <param name="ServeTime">When it is served, <c>HH:mm</c>.</param>
/// <param name="DishCount">How many dishes it has.</param>
public sealed record MenuSummaryDetail(
    Guid Id,
    string Name,
    DateOnly Date,
    [property: JsonConverter(typeof(ServeTimeConverter))] TimeOnly ServeTime,
    int DishCount
);
