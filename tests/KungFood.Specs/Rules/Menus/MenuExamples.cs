using KungFood.Domain.Menus;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Menus;

// What the menu tests share: a dinner on 25 December 2026 at 17:00 and dishes built without a store.
internal static class MenuExamples
{
    public static readonly DateOnly Christmas = new(2026, 12, 25);
    public static readonly TimeOnly Five = new(17, 0);

    public static Menu Dinner(params MenuDish[] dishes) =>
        new(Guid.NewGuid(), "Christmas dinner", Christmas, Five, dishes);

    public static MenuDish Dish(string title, Guid? recipe = null, Rational? scale = null) =>
        new(Guid.NewGuid(), recipe ?? Guid.NewGuid(), title, scale ?? Rational.One);

    public static TimedDish Timed(
        string title,
        int? total = null,
        int? prep = null,
        int? cook = null
    ) =>
        new(
            Guid.NewGuid(),
            title,
            new RecipeListing(
                Guid.NewGuid(),
                title,
                DateTimeOffset.UnixEpoch,
                TotalMinutes: total,
                PrepMinutes: prep,
                CookMinutes: cook
            )
        );

    public static MenuTimeline Timeline(DateOnly date, TimeOnly time, params TimedDish[] dishes) =>
        MenuTimeline.Of(date, time, dishes);

    public static string[] Lines(MenuTimeline timeline) =>
        [
            .. timeline.Entries.Select(e =>
                $"{e.At:yyyy-MM-dd HH:mm} {e.Kind}{(e.Title is null ? "" : " " + e.Title)}"
            ),
        ];
}
