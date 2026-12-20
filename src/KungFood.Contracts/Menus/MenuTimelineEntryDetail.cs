using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One line of a menu's timeline.</summary>
/// <param name="At">A local date and time with no zone, such as <c>2026-12-25T12:30:00</c>. It can be on a day before the menu's.</param>
/// <param name="Kind">Start, start cooking, or serve.</param>
/// <param name="DishId">The dish the entry is for. Absent for serve.</param>
/// <param name="Title">The dish's title. Absent for serve.</param>
public sealed record MenuTimelineEntryDetail(
    DateTime At,
    MenuTimelineKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? DishId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Title = null
);
