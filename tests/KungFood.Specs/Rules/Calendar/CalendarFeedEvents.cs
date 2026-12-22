using KungFood.Domain.Calendar;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Calendar.CalendarFeedScenes;

namespace KungFood.Specs.Rules.Calendar;

public class CalendarFeedEvents
{
    [Test]
    public async Task An_empty_feed_is_a_calendar_with_its_version_producer_scale_and_name_and_every_line_ends_in_CRLF()
    {
        var text = CalendarFeedWriter.Write(Stamp, [], Roster);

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

        var first = Lines(CalendarFeedWriter.Write(Stamp, [meal], Roster));
        var later = Lines(CalendarFeedWriter.Write(Stamp.AddDays(3), [meal], Roster));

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

        var lines = Lines(CalendarFeedWriter.Write(Stamp, [meal], Roster));

        await Assert.That(lines).Contains("DTSTART;VALUE=DATE:20261231");
        await Assert.That(lines).Contains("DTEND;VALUE=DATE:20270101");
    }

    [Test]
    public async Task Eating_out_is_named_so_and_leftovers_name_the_recipe_they_are_of()
    {
        var out_ = Meal(PlannedMealKind.EatingOut, null, new DateOnly(2026, 12, 15), 0);
        var leftovers = Meal(PlannedMealKind.Leftovers, "Chili", new DateOnly(2026, 12, 16), 0);

        var lines = Lines(CalendarFeedWriter.Write(Stamp, [out_, leftovers], Roster));

        await Assert.That(lines).Contains("SUMMARY:Eating out");
        await Assert.That(lines).Contains("SUMMARY:Leftovers: Chili");
    }

    [Test]
    public async Task A_recipe_that_is_gone_keeps_its_title_and_the_description_says_it_was_deleted()
    {
        var gone = RecipeMeal("Old stew", new DateOnly(2026, 12, 15)) with { RecipeGone = true };

        var lines = Lines(CalendarFeedWriter.Write(Stamp, [gone], Roster));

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

        var described = Description(CalendarFeedWriter.Write(Stamp, [meal], Roster));
        var plainly = Description(CalendarFeedWriter.Write(Stamp, [plain], Roster));

        await Assert.That(described).IsEqualTo("Eating: Robin\\nScale: 3/2\\nNote: Less spice");
        await Assert.That(plainly).IsEqualTo("Eating: Sam\\, Robin");
    }

    [Test]
    public async Task A_whole_number_scale_is_written_without_a_denominator()
    {
        var meal = RecipeMeal("Chili", new DateOnly(2026, 12, 15), scale: new Rational(2, 1));

        await Assert
            .That(Description(CalendarFeedWriter.Write(Stamp, [meal], Roster)))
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
            .That(Description(CalendarFeedWriter.Write(Stamp, [meal], Roster)))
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

        var lines = Lines(CalendarFeedWriter.Write(Stamp, [kept, skipped], Roster));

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

        var lines = Lines(CalendarFeedWriter.Write(Stamp, [late, before, early], Roster));

        await Assert
            .That(lines.Where(l => l.StartsWith("SUMMARY:")))
            .IsEquivalentTo(
                ["SUMMARY:Breakfast", "SUMMARY:Dinner", "SUMMARY:Dessert"],
                CollectionOrdering.Matching
            );
    }
}
