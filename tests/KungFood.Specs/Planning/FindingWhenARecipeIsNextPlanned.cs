using FluentResults;
using KungFood.Application.Planning;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class FindingWhenARecipeIsNextPlanned
{
    [Test]
    public async Task A_recipe_planned_on_Thursday_is_next_planned_on_Thursday_from_the_Monday()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(3), 2, 1);

        var next = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, chili.Id, Week)
        );

        await Assert.That(next.Value).IsEqualTo(Day(3));
    }

    [Test]
    public async Task The_earliest_day_on_or_after_the_given_date_wins_across_weeks_and_the_given_date_counts()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));
        await PlanRecipe(system, sam, chili, Day(5));
        await PlanRecipe(system, sam, chili, NextWeek.AddDays(1), week: NextWeek);

        var onTheDay = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, chili.Id, Day(5))
        );
        var afterIt = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, chili.Id, Day(6))
        );
        var past = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, chili.Id, NextWeek.AddDays(2))
        );

        await Assert.That(onTheDay.Value).IsEqualTo(Day(5));
        await Assert.That(afterIt.Value).IsEqualTo(NextWeek.AddDays(1));
        await Assert.That(past.Value).IsNull();
    }

    [Test]
    public async Task A_recipe_never_planned_has_no_next_day_and_another_recipes_meals_do_not_count()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        await PlanRecipe(system, sam, soup, Day(1));
        await PlanEatingOut(system, sam, Day(2));

        var next = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, chili.Id, Week)
        );

        await Assert.That(next.IsSuccess).IsTrue();
        await Assert.That(next.Value).IsNull();
    }

    [Test]
    public async Task A_recipe_that_does_not_exist_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var next = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, Guid.NewGuid(), Week)
        );

        await Assert.That(next.IsFailed).IsTrue();
    }
}
