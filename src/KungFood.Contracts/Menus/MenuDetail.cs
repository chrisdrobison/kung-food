using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A menu with its dishes and the timeline counted back from serving.</summary>
/// <param name="Id">The menu's id.</param>
/// <param name="Name">The menu's name.</param>
/// <param name="Date">The day, <c>yyyy-MM-dd</c>.</param>
/// <param name="ServeTime">When it is served, <c>HH:mm</c>.</param>
/// <param name="Dishes">The dishes in the order they were added.</param>
/// <param name="Timeline">When to start each dish, in time order and ending with serve. Worked out on every read from the recipes' times; scale does not change it.</param>
/// <param name="UntimedDishIds">The dishes whose recipe has no time to count back from. A dish whose recipe is gone is in neither list.</param>
/// <param name="People">How many people it is for. Absent when not said.</param>
public sealed record MenuDetail(
    Guid Id,
    string Name,
    DateOnly Date,
    [property: JsonConverter(typeof(ServeTimeConverter))] TimeOnly ServeTime,
    IReadOnlyList<MenuDishDetail> Dishes,
    IReadOnlyList<MenuTimelineEntryDetail> Timeline,
    IReadOnlyList<Guid> UntimedDishIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? People = null
);
