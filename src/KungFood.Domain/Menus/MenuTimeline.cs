namespace KungFood.Domain.Menus;

/// <summary>
/// When to start each dish, counted back from serving. Never stored: it is worked out from the recipes' times each time it is read.
/// <paramref name="UntimedDishIds"/> are the dishes with no time to count back from.
/// </summary>
public sealed record MenuTimeline(
    IReadOnlyList<MenuTimelineEntry> Entries,
    IReadOnlyList<Guid> UntimedDishIds
)
{
    /// <summary>When the first dish is begun; null when no dish has a time.</summary>
    public DateTime? FirstStartAt =>
        Entries is [{ Kind: not MenuTimelineKind.Serve } first, ..] ? first.At : null;

    /// <summary>
    /// A dish starts at serving minus <see cref="Recipes.RecipeListing.ShownMinutes"/>, and starts cooking at serving minus its cook time when that is
    /// known and the shown time is unknown or longer. When the cook time is the shown time or longer, the one entry at the shown time starts cooking. Entries are in time order; equal times keep dish order, a start before a start cooking, and serve last.
    /// </summary>
    public static MenuTimeline BuildTimeline(
        DateOnly date,
        TimeOnly serveTime,
        IEnumerable<TimedDish> dishes
    )
    {
        var serving = date.ToDateTime(serveTime);
        var entries = new List<(MenuTimelineEntry Entry, int Order)>();
        var untimed = new List<Guid>();
        var order = 0;
        foreach (var dish in dishes)
        {
            var shown = dish.Recipe.ShownMinutes;
            var cook = dish.Recipe.CookMinutes;
            if (shown is null && cook is null)
                untimed.Add(dish.DishId);
            if (shown is { } start)
            {
                var kind = cook >= start ? MenuTimelineKind.StartCooking : MenuTimelineKind.Start;
                entries.Add((CreateEntryBefore(serving, start, kind, dish), order));
            }
            if (cook is { } cooking && (shown is null || shown > cooking))
                entries.Add(
                    (
                        CreateEntryBefore(serving, cooking, MenuTimelineKind.StartCooking, dish),
                        order
                    )
                );
            order++;
        }
        return new MenuTimeline(
            [
                .. entries
                    .OrderBy(e => e.Entry.At)
                    .ThenBy(e => e.Order)
                    .ThenBy(e => e.Entry.Kind)
                    .Select(e => e.Entry),
                new MenuTimelineEntry(serving, MenuTimelineKind.Serve, null, null),
            ],
            untimed
        );
    }

    private static MenuTimelineEntry CreateEntryBefore(
        DateTime serving,
        int minutes,
        MenuTimelineKind kind,
        TimedDish dish
    )
    {
        var ticks = TimeSpan.FromMinutes(minutes).Ticks;
        var at =
            serving.Ticks - DateTime.MinValue.Ticks > ticks
                ? serving.AddTicks(-ticks)
                : DateTime.MinValue;
        return new MenuTimelineEntry(at, kind, dish.DishId, dish.Title);
    }
}
