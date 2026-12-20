namespace KungFood.Domain.Menus;

/// <summary>One line of a timeline. <paramref name="At"/> is a wall-clock date and time with no zone. A serve entry has no dish.</summary>
public sealed record MenuTimelineEntry(
    DateTime At,
    MenuTimelineKind Kind,
    Guid? DishId,
    string? Title
);
