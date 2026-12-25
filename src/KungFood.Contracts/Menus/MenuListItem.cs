using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A menu as a list shows it.</summary>
/// <param name="Id">The menu's id.</param>
/// <param name="Name">The menu's name.</param>
/// <param name="Date">The day, <c>yyyy-MM-dd</c>.</param>
/// <param name="ServeTime">When it is served, <c>HH:mm</c>.</param>
/// <param name="Dishes">Its dishes in the order they are on the menu.</param>
/// <param name="People">How many people it is for. Absent when not said.</param>
/// <param name="FirstStartAt">When the first dish is begun, a local date and time with no zone. It can be on a day before the menu's. Absent when no dish has a time.</param>
public sealed record MenuListItem(
    Guid Id,
    string Name,
    DateOnly Date,
    [property: JsonConverter(typeof(ServeTimeConverter))] TimeOnly ServeTime,
    IReadOnlyList<MenuListDish> Dishes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? People = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTime? FirstStartAt = null
);
