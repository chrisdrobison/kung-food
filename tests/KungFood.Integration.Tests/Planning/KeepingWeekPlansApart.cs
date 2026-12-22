using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class KeepingWeekPlansApart
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_plan_nor_plans_a_recipe_of_ours()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var theirRead = await App.Read(alex);
        var theirPlan = await App.Plan(alex, chili, GetDay(1));
        var theirChange = await App.Change(alex, meal, 2, 1, null, "mine");
        var theirMove = await App.Place(alex, meal, GetDay(2), 0);
        var theirRemove = await App.Remove(alex, meal);
        var theirNext = await App.Send<Result<DateOnly?>>(
            new GetNextPlannedDay(alex, chili.Id, Week)
        );

        await Assert.That(theirRead.Meals).IsEmpty();
        await Assert.That(theirPlan.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(theirChange.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(theirMove.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(theirRemove.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(theirNext.HasError<NoSuchRecipe>()).IsTrue();
        var kept = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(kept.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(kept.Meal.Note).IsNull();
        await Assert.That((await App.Read(alex)).Meals).IsEmpty();
    }

    [Test]
    public async Task Next_week_is_empty_and_a_meal_added_there_does_not_show_in_this_week()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));

        var nextWeekBefore = await App.Read(sam, NextWeek);
        await App.Plan(sam, chili, NextWeek.AddDays(2), week: NextWeek);

        var thisWeek = await App.Read(sam);
        var nextWeek = await App.Read(sam, NextWeek);
        await Assert.That(nextWeekBefore.Meals).IsEmpty();
        await Assert.That(thisWeek.Meals.Single().Meal.Day).IsEqualTo(GetDay(1));
        await Assert.That(nextWeek.Meals.Single().Meal.Day).IsEqualTo(NextWeek.AddDays(2));
    }

    [Test]
    public async Task A_meal_of_one_week_is_not_found_through_another_week()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.PlanEatingOut(sam, GetDay(1));
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var removed = await App.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam, NextWeek, meal)
        );

        await Assert.That(removed.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(1);
    }
}
