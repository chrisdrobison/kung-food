using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Calendar;

/// <summary>Builds the meals and roster for the feed text rules.</summary>
internal static class CalendarFeedScenes
{
    public static readonly DateTimeOffset Stamp = new(2026, 12, 11, 8, 30, 15, TimeSpan.Zero);

    public static readonly Eater Sam = new(
        Guid.Parse("00000000-0000-0000-0000-00000000000a"),
        "Sam",
        null,
        []
    );

    public static readonly Eater Robin = new(
        Guid.Parse("00000000-0000-0000-0000-00000000000b"),
        "Robin",
        null,
        []
    );

    public static readonly IReadOnlyList<Eater> Roster = [Sam, Robin];

    public static PlannedMealView CreateRecipeMeal(
        string title,
        DateOnly day,
        int position = 0,
        Rational? scale = null,
        string? note = null
    ) => CreateMeal(PlannedMealKind.Recipe, title, day, position, scale ?? Rational.One, note);

    public static PlannedMealView CreateMeal(
        PlannedMealKind kind,
        string? title,
        DateOnly day,
        int position,
        Rational? scale = null,
        string? note = null
    )
    {
        var planned = new PlannedMeal(
            Guid.NewGuid(),
            day,
            position,
            kind,
            kind == PlannedMealKind.Recipe ? Guid.NewGuid() : null,
            kind == PlannedMealKind.Recipe ? title : null,
            scale ?? Rational.One,
            [Sam.Id, Robin.Id],
            note
        );
        return new PlannedMealView(planned, title, false, [Sam.Id, Robin.Id], true, []);
    }

    public static string Unfold(string text) => text.Replace("\r\n ", "");

    public static string[] SplitPhysicalLines(string text) =>
        text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    public static string[] SplitLines(string text) =>
        Unfold(text).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    public static string ReadDescriptionLine(string text) =>
        SplitLines(text).Single(l => l.StartsWith("DESCRIPTION:"))["DESCRIPTION:".Length..];
}
