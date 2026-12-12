using System.Text;
using KungFood.Domain.Calendar;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Calendar;

public class WritingTheCalendarFeed
{
    private static readonly DateTimeOffset Stamp = new(2026, 12, 11, 8, 30, 15, TimeSpan.Zero);
    private static readonly Eater Sam = new(
        Guid.Parse("00000000-0000-0000-0000-00000000000a"),
        "Sam",
        null,
        []
    );
    private static readonly Eater Robin = new(
        Guid.Parse("00000000-0000-0000-0000-00000000000b"),
        "Robin",
        null,
        []
    );
    private static readonly IReadOnlyList<Eater> Roster = [Sam, Robin];

    [Test]
    public async Task An_empty_feed_is_a_calendar_with_its_version_producer_scale_and_name_and_every_line_ends_in_CRLF()
    {
        var text = CalendarFeedText.Write(Stamp, [], Roster);

        await Assert
            .That(text)
            .IsEqualTo(
                "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Kung Food//Meal plan//EN\r\nCALSCALE:GREGORIAN\r\nX-WR-CALNAME:Kung Food meal plan\r\nEND:VCALENDAR\r\n"
            );
    }

    [Test]
    public async Task A_meal_is_one_all_day_event_ending_the_next_day_with_a_stable_id_and_the_time_of_writing()
    {
        var meal = RecipeMeal("Chili", new DateOnly(2026, 12, 15));

        var first = Lines(CalendarFeedText.Write(Stamp, [meal], Roster));
        var later = Lines(CalendarFeedText.Write(Stamp.AddDays(3), [meal], Roster));

        await Assert.That(first).Contains($"UID:{meal.Meal.Id}@kungfood");
        await Assert.That(first).Contains("DTSTAMP:20261211T083015Z");
        await Assert.That(first).Contains("DTSTART;VALUE=DATE:20261215");
        await Assert.That(first).Contains("DTEND;VALUE=DATE:20261216");
        await Assert.That(first).Contains("SUMMARY:Chili");
        await Assert.That(first.Count(l => l == "BEGIN:VEVENT")).IsEqualTo(1);
        await Assert.That(later).Contains($"UID:{meal.Meal.Id}@kungfood");
        await Assert.That(later).Contains("DTSTAMP:20261214T083015Z");
    }

    [Test]
    public async Task An_event_on_the_last_day_of_the_year_ends_on_the_first_of_the_next()
    {
        var meal = RecipeMeal("Black-eyed peas", new DateOnly(2026, 12, 31));

        var lines = Lines(CalendarFeedText.Write(Stamp, [meal], Roster));

        await Assert.That(lines).Contains("DTSTART;VALUE=DATE:20261231");
        await Assert.That(lines).Contains("DTEND;VALUE=DATE:20270101");
    }

    [Test]
    public async Task Eating_out_is_named_so_and_leftovers_name_the_recipe_they_are_of()
    {
        var out_ = Meal(PlannedMealKind.EatingOut, null, new DateOnly(2026, 12, 15), 0);
        var leftovers = Meal(PlannedMealKind.Leftovers, "Chili", new DateOnly(2026, 12, 16), 0);

        var lines = Lines(CalendarFeedText.Write(Stamp, [out_, leftovers], Roster));

        await Assert.That(lines).Contains("SUMMARY:Eating out");
        await Assert.That(lines).Contains("SUMMARY:Leftovers: Chili");
    }

    [Test]
    public async Task A_recipe_that_is_gone_keeps_its_title_and_the_description_says_it_was_deleted()
    {
        var gone = RecipeMeal("Old stew", new DateOnly(2026, 12, 15)) with { RecipeGone = true };

        var lines = Lines(CalendarFeedText.Write(Stamp, [gone], Roster));

        await Assert.That(lines).Contains("SUMMARY:Old stew");
        await Assert
            .That(lines.Single(l => l.StartsWith("DESCRIPTION:")))
            .Contains("This recipe was deleted.");
    }

    [Test]
    public async Task The_description_names_who_eats_gives_the_scale_only_when_it_is_not_one_as_a_fraction_and_carries_the_note()
    {
        var meal = RecipeMeal(
            "Chili",
            new DateOnly(2026, 12, 15),
            scale: new Rational(3, 2),
            note: "Less spice"
        ) with
        {
            EaterIds = [Robin.Id],
            Everyone = false,
        };
        var plain = RecipeMeal("Soup", new DateOnly(2026, 12, 16));

        var described = Description(CalendarFeedText.Write(Stamp, [meal], Roster));
        var plainly = Description(CalendarFeedText.Write(Stamp, [plain], Roster));

        await Assert.That(described).IsEqualTo("Eating: Robin\\nScale: 3/2\\nNote: Less spice");
        await Assert.That(plainly).IsEqualTo("Eating: Sam\\, Robin");
    }

    [Test]
    public async Task A_whole_number_scale_is_written_without_a_denominator()
    {
        var meal = RecipeMeal("Chili", new DateOnly(2026, 12, 15), scale: new Rational(2, 1));

        await Assert
            .That(Description(CalendarFeedText.Write(Stamp, [meal], Roster)))
            .IsEqualTo("Eating: Sam\\, Robin\\nScale: 2");
    }

    [Test]
    public async Task A_meal_whose_eaters_have_all_left_says_nobody_is_listed()
    {
        var meal = RecipeMeal("Chili", new DateOnly(2026, 12, 15)) with
        {
            EaterIds = [],
            Everyone = false,
        };

        await Assert
            .That(Description(CalendarFeedText.Write(Stamp, [meal], Roster)))
            .IsEqualTo("Eating: nobody listed");
    }

    [Test]
    public async Task A_meal_marked_not_cooked_is_left_out()
    {
        var kept = RecipeMeal("Chili", new DateOnly(2026, 12, 15));
        var skipped = RecipeMeal("Soup", new DateOnly(2026, 12, 16)) with
        {
            Outcome = PlannedOutcome.Skipped,
        };

        var lines = Lines(CalendarFeedText.Write(Stamp, [kept, skipped], Roster));

        await Assert
            .That(lines.Where(l => l.StartsWith("SUMMARY:")))
            .IsEquivalentTo(["SUMMARY:Chili"]);
    }

    [Test]
    public async Task Events_come_by_day_then_by_the_place_in_the_day_whatever_order_the_meals_were_given_in()
    {
        var late = RecipeMeal("Dessert", new DateOnly(2026, 12, 15), position: 1);
        var early = RecipeMeal("Dinner", new DateOnly(2026, 12, 15), position: 0);
        var before = RecipeMeal("Breakfast", new DateOnly(2026, 12, 14), position: 3);

        var lines = Lines(CalendarFeedText.Write(Stamp, [late, before, early], Roster));

        await Assert
            .That(lines.Where(l => l.StartsWith("SUMMARY:")))
            .IsEquivalentTo(
                ["SUMMARY:Breakfast", "SUMMARY:Dinner", "SUMMARY:Dessert"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Text_is_escaped_with_backslashes_semicolons_commas_and_newlines()
    {
        var meal = RecipeMeal(
            "Mac; cheese, with \\ more",
            new DateOnly(2026, 12, 15),
            note: "one\r\ntwo\nthree\rfour"
        );

        var text = CalendarFeedText.Write(Stamp, [meal], Roster);

        await Assert.That(Unfold(text)).Contains("SUMMARY:Mac\\; cheese\\, with \\\\ more\r\n");
        await Assert.That(Unfold(text)).Contains("Note: one\\ntwo\\nthree\\nfour\r\n");
        await Assert.That(text.Replace("\r\n", "")).DoesNotContain("\n");
        await Assert.That(text.Replace("\r\n", "")).DoesNotContain("\r");
    }

    [Test]
    public async Task A_line_longer_than_75_octets_is_folded_with_CRLF_and_a_space_and_unfolds_to_the_original()
    {
        var title = string.Concat(Enumerable.Repeat("Slow-cooked chili with beans ", 8)).Trim();
        var meal = RecipeMeal(title, new DateOnly(2026, 12, 15));

        var text = CalendarFeedText.Write(Stamp, [meal], Roster);

        await Assert
            .That(PhysicalLines(text).Max(l => Encoding.UTF8.GetByteCount(l)))
            .IsLessThanOrEqualTo(75);
        await Assert.That(text).Contains("\r\n ");
        await Assert.That(Lines(text)).Contains($"SUMMARY:{title}");
    }

    [Test]
    [Arguments("é")]
    [Arguments("日")]
    [Arguments("🍲")]
    public async Task Folding_never_splits_a_multi_byte_character_wherever_the_fold_falls(
        string character
    )
    {
        for (var shift = 0; shift < 5; shift++)
        {
            var title =
                new string('a', 60 + shift) + string.Concat(Enumerable.Repeat(character, 30));
            var meal = RecipeMeal(title, new DateOnly(2026, 12, 15));

            var text = CalendarFeedText.Write(Stamp, [meal], Roster);

            await Assert
                .That(PhysicalLines(text).Max(l => Encoding.UTF8.GetByteCount(l)))
                .IsLessThanOrEqualTo(75);
            await Assert.That(Lines(text)).Contains($"SUMMARY:{title}");
            await Assert
                .That(Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text)))
                .IsEqualTo(text);
            foreach (var line in PhysicalLines(text))
                await Assert
                    .That(char.IsLowSurrogate(line[^1]) && !char.IsHighSurrogate(line[^2]))
                    .IsFalse();
        }
    }

    private static PlannedMealView RecipeMeal(
        string title,
        DateOnly day,
        int position = 0,
        Rational? scale = null,
        string? note = null
    ) => Meal(PlannedMealKind.Recipe, title, day, position, scale ?? Rational.One, note);

    private static PlannedMealView Meal(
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

    private static string Unfold(string text) => text.Replace("\r\n ", "");

    private static string[] PhysicalLines(string text) =>
        text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    private static string[] Lines(string text) =>
        Unfold(text).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

    private static string Description(string text) =>
        Lines(text).Single(l => l.StartsWith("DESCRIPTION:"))["DESCRIPTION:".Length..];
}
