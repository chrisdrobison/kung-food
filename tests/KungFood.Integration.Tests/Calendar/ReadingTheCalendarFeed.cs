using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Calendar.CalendarScenes;

namespace KungFood.Integration.Tests.Calendar;

// The text itself is in Specs/Rules/Calendar; the window's dates are there too, and here the clock's date and the stored weeks meet them.
public class ReadingTheCalendarFeed
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task The_feed_holds_the_households_planned_meals_as_calendar_text_in_the_order_of_the_plan()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var soup = await App.MakeRecipe(sam, "Soup");
        await App.PlanRecipe(sam, soup, Day(2));
        await App.PlanRecipe(sam, chili, Day(1), 3, 2, note: "Hot");
        await App.PlanEatingOut(sam, Day(1));
        var secret = await App.TurnOn(sam);

        var text = await App.FeedText(secret);

        await Assert.That(text).StartsWith("BEGIN:VCALENDAR\r\n");
        await Assert
            .That(Summaries(text))
            .IsEquivalentTo(["Chili", "Eating out", "Soup"], CollectionOrdering.Matching);
        await Assert.That(text).Contains("DTSTAMP:20261207T090000Z");
        await Assert.That(text).Contains("Scale: 3/2");
        await Assert.That(text).Contains("Note: Hot");
    }

    [Test]
    public async Task Leftovers_name_the_recipe_they_are_of_and_a_deleted_recipe_keeps_the_title_it_was_planned_with()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var old = await App.MakeRecipe(sam, "Old stew");
        var planned = (await App.PlanRecipe(sam, chili, Day(1))).Value;
        await App.PlanLeftovers(sam, MealOn(planned, Day(1), 0).Meal.Id, Day(2));
        await App.PlanRecipe(sam, old, Day(3));
        await App.Send<Result>(new DeleteRecipe(sam, old.Id));
        var secret = await App.TurnOn(sam);

        var text = await App.FeedText(secret);

        await Assert
            .That(Summaries(text))
            .IsEquivalentTo(["Chili", "Leftovers: Chili", "Old stew"], CollectionOrdering.Matching);
        await Assert.That(text).Contains("This recipe was deleted.");
    }

    [Test]
    public async Task A_recipe_that_was_renamed_shows_under_its_current_title()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        await App.PlanRecipe(sam, chili, Day(1));
        await App.Send<Result<Domain.Recipes.Recipe>>(
            new UpdateRecipe(sam, chili.Id, chili.Version, "Chilli con carne", [], [])
        );
        var secret = await App.TurnOn(sam);

        var text = await App.FeedText(secret);

        await Assert.That(Summaries(text)).IsEquivalentTo(["Chilli con carne"]);
    }

    [Test]
    public async Task A_meal_marked_not_cooked_is_left_out()
    {
        var sam = await App.NewHouseholdAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var soup = await App.MakeRecipe(sam, "Soup");
        var planned = (await App.PlanRecipe(sam, chili, Day(1))).Value;
        await App.PlanRecipe(sam, soup, Day(2));
        await App.Send<Result<WeekPlanView>>(
            new SkipPlannedMeal(sam, Week, MealOn(planned, Day(1), 0).Meal.Id, true, Day(3))
        );
        var secret = await App.TurnOn(sam);

        var text = await App.FeedText(secret);

        await Assert.That(Summaries(text)).IsEquivalentTo(["Soup"]);
    }

    [Test]
    public async Task The_feed_holds_the_weeks_of_the_window_with_both_edges_in_and_nothing_beyond()
    {
        var sam = await App.NewHouseholdAsync();
        foreach (var day in new[] { FirstDay.AddDays(-1), FirstDay, LastDay, LastDay.AddDays(1) })
            await App.PlanEatingOut(sam, day, $"on {day:yyyy-MM-dd}");
        var secret = await App.TurnOn(sam);

        var text = await App.FeedText(secret);

        await Assert.That(Summaries(text)).IsEquivalentTo(["Eating out", "Eating out"]);
        await Assert.That(text).Contains("DTSTART;VALUE=DATE:20261109");
        await Assert.That(text).Contains("DTSTART;VALUE=DATE:20270307");
        await Assert.That(text).DoesNotContain("DTSTART;VALUE=DATE:20261108");
        await Assert.That(text).DoesNotContain("DTSTART;VALUE=DATE:20270308");
    }

    [Test]
    public async Task The_window_follows_the_clock_so_a_meal_that_was_out_of_it_comes_in()
    {
        var sam = await App.NewHouseholdAsync();
        await App.PlanEatingOut(sam, LastDay.AddDays(1), "later");
        var secret = await App.TurnOn(sam);
        var before = await App.FeedText(secret);

        App.Clock.Advance(TimeSpan.FromDays(7));

        var after = await App.FeedText(secret);
        await Assert.That(before).DoesNotContain("BEGIN:VEVENT");
        await Assert.That(after).Contains("DTSTART;VALUE=DATE:20270308");
    }

    [Test]
    public async Task Another_households_meals_never_appear()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var chili = await App.MakeRecipe(sam, "Chili");
        var tacos = await App.MakeRecipe(alex, "Tacos");
        await App.PlanRecipe(sam, chili, Day(1));
        await App.PlanRecipe(alex, tacos, Day(1));
        var secret = await App.TurnOn(sam);

        var text = await App.FeedText(secret);

        await Assert.That(Summaries(text)).IsEquivalentTo(["Chili"]);
        await Assert.That(text).DoesNotContain("Tacos");
    }
}
