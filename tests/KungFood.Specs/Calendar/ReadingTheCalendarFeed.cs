using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Calendar;
using KungFood.Domain.Planning;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Calendar;

public class ReadingTheCalendarFeed
{
    // The fake clock starts on Monday 7 December 2026, so the window is 9 November 2026 to 7 March 2027.
    private static readonly DateOnly FirstDay = new(2026, 11, 9);
    private static readonly DateOnly LastDay = new(2027, 3, 7);

    [Test]
    public async Task The_feed_holds_the_households_planned_meals_as_calendar_text_in_the_order_of_the_plan()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        await PlanRecipe(system, sam, soup, Day(2));
        await PlanRecipe(system, sam, chili, Day(1), 3, 2, note: "Hot");
        await PlanEatingOut(system, sam, Day(1));
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert.That(text).StartsWith("BEGIN:VCALENDAR\r\n");
        await Assert
            .That(Summaries(text))
            .IsEquivalentTo(
                ["Chili", "Eating out", "Soup"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(text).Contains("DTSTAMP:20261207T090000Z");
        await Assert.That(text).Contains("Scale: 3/2");
        await Assert.That(text).Contains("Note: Hot");
    }

    [Test]
    public async Task Leftovers_name_the_recipe_they_are_of_and_a_deleted_recipe_keeps_the_title_it_was_planned_with()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        var old = await MakeRecipe(system, sam, "Old stew");
        await PlanRecipe(system, sam, chili, Day(1));
        var source = MealOn(await Read(system, sam), Day(1), 0).Meal;
        await PlanLeftovers(system, sam, source.Id, Day(2));
        await PlanRecipe(system, sam, old, Day(3));
        await system.Send<Result>(new DeleteRecipe(sam.Caller, old.Id));
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert
            .That(Summaries(text))
            .IsEquivalentTo(
                ["Chili", "Leftovers: Chili", "Old stew"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(text).Contains("This recipe was deleted.");
    }

    [Test]
    public async Task A_recipe_that_was_renamed_shows_under_its_current_title()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));
        await system.Send<Result<Domain.Recipes.Recipe>>(
            new UpdateRecipe(sam.Caller, chili.Id, chili.Version, "Chilli con carne", [], [])
        );
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert.That(Summaries(text)).IsEquivalentTo(["Chilli con carne"]);
    }

    [Test]
    public async Task A_meal_marked_not_cooked_is_left_out()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        await PlanRecipe(system, sam, chili, Day(1));
        await PlanRecipe(system, sam, soup, Day(2));
        var skipped = MealOn(await Read(system, sam), Day(1), 0).Meal;
        await system.Send<Result<WeekPlanView>>(
            new SkipPlannedMeal(sam.Caller, Week, skipped.Id, true, Day(3))
        );
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert.That(Summaries(text)).IsEquivalentTo(["Soup"]);
    }

    [Test]
    public async Task The_window_runs_from_four_weeks_before_this_one_to_twelve_weeks_after_both_edges_in()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        foreach (var day in new[] { FirstDay.AddDays(-1), FirstDay, LastDay, LastDay.AddDays(1) })
            await Eat(system, sam, day, $"on {day:yyyy-MM-dd}");
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert.That(Summaries(text)).IsEquivalentTo(["Eating out", "Eating out"]);
        await Assert.That(text).Contains("DTSTART;VALUE=DATE:20261109");
        await Assert.That(text).Contains("DTSTART;VALUE=DATE:20270307");
        await Assert.That(text).DoesNotContain("DTSTART;VALUE=DATE:20261108");
        await Assert.That(text).DoesNotContain("DTSTART;VALUE=DATE:20270308");
    }

    [Test]
    public async Task On_a_Sunday_the_window_is_still_counted_from_the_Monday_that_week_started_on()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Eat(system, sam, FirstDay.AddDays(-1), "before");
        await Eat(system, sam, FirstDay, "first");
        system.Fake<FakeClock>().Advance(TimeSpan.FromDays(6));
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert.That(text).Contains("DTSTART;VALUE=DATE:20261109");
        await Assert.That(text).DoesNotContain("DTSTART;VALUE=DATE:20261108");
    }

    [Test]
    public async Task The_window_follows_the_clock_so_a_meal_that_was_out_of_it_comes_in()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Eat(system, sam, LastDay.AddDays(1), "later");
        var secret = await TurnOn(system, sam);
        var before = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        system.Fake<FakeClock>().Advance(TimeSpan.FromDays(7));

        var after = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;
        await Assert.That(before).DoesNotContain("BEGIN:VEVENT");
        await Assert.That(after).Contains("DTSTART;VALUE=DATE:20270308");
    }

    [Test]
    public async Task Another_households_meals_never_appear()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var chili = await MakeRecipe(system, sam, "Chili");
        var tacos = await MakeRecipe(system, alex, "Tacos");
        await PlanRecipe(system, sam, chili, Day(1));
        await PlanRecipe(system, alex, tacos, Day(1));
        var secret = await TurnOn(system, sam);

        var text = (await system.Send<Result<string>>(new ReadCalendarFeed(secret))).Value;

        await Assert.That(Summaries(text)).IsEquivalentTo(["Chili"]);
        await Assert.That(text).DoesNotContain("Alex");
    }

    private static async Task<string> TurnOn(SpecSystem system, SignedUpAccount who) =>
        (await system.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(who.Caller)))
            .Value
            .Secret;

    private static Task Eat(SpecSystem system, SignedUpAccount who, DateOnly day, string note) =>
        system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                who.Caller,
                day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
                day,
                PlannedMealKind.EatingOut,
                null,
                null,
                null,
                null,
                note
            )
        );

    private static string[] Summaries(string text) =>
        [
            .. text.Replace("\r\n ", "")
                .Split("\r\n")
                .Where(l => l.StartsWith("SUMMARY:"))
                .Select(l => l["SUMMARY:".Length..]),
        ];
}
