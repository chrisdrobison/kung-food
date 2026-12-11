using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class KeepingWeekPlansApart
{
    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_plan_nor_plans_a_recipe_of_ours()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var theirRead = await Read(system, alex);
        var theirPlan = await PlanRecipe(system, alex, chili, Day(1));
        var theirChange = await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(alex.Caller, Week, meal.Id, 2, 1, null, "mine")
        );
        var theirMove = await Place(system, alex, meal.Id, Day(2), 0);
        var theirRemove = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(alex.Caller, Week, meal.Id)
        );
        var theirNext = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(alex.Caller, chili.Id, Week)
        );

        await Assert.That(theirRead.Meals).IsEmpty();
        await Assert.That(theirPlan.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(theirChange.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(theirMove.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(theirRemove.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(theirNext.HasError<NoSuchRecipe>()).IsTrue();
        var kept = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(kept.Meal.Scale).IsEqualTo(KungFood.Kitchen.Rational.One);
        await Assert.That(kept.Meal.Note).IsNull();
        await Assert.That((await Read(system, alex)).Meals).IsEmpty();
    }

    [Test]
    public async Task Next_week_is_empty_and_a_meal_added_there_does_not_show_in_this_week()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));

        var nextWeekBefore = await Read(system, sam, NextWeek);
        await PlanRecipe(system, sam, chili, NextWeek.AddDays(2), week: NextWeek);

        var thisWeek = await Read(system, sam);
        var nextWeek = await Read(system, sam, NextWeek);
        await Assert.That(nextWeekBefore.Meals).IsEmpty();
        await Assert.That(thisWeek.Meals.Count).IsEqualTo(1);
        await Assert.That(thisWeek.Meals.Single().Meal.Day).IsEqualTo(Day(1));
        await Assert.That(nextWeek.Meals.Single().Meal.Day).IsEqualTo(NextWeek.AddDays(2));
    }

    [Test]
    public async Task A_meal_of_one_week_is_not_found_through_another_week()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await PlanEatingOut(system, sam, Day(1));
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var removed = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam.Caller, NextWeek, meal.Id)
        );

        await Assert.That(removed.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals.Count).IsEqualTo(1);
    }
}
