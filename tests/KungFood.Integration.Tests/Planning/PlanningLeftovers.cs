using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class PlanningLeftovers
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller Sam, Guid DalMeal)> PlanDalOnTuesdayAsync()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Plan(sam, await App.CreateRecipeAsync(sam, "Dal"), GetDay(1));
        return (sam, await App.GetOnlyMealOnAsync(sam, GetDay(1)));
    }

    [Test]
    public async Task Leftovers_name_their_source_and_the_offered_scale_raises_it_in_the_same_change()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();

        var planned = await App.PlanLeftovers(sam, dalMeal, GetDay(3), 2, 1);

        await Assert.That(planned.IsSuccess).IsTrue();
        var week = await App.Read(sam);
        var leftovers = week.GetMealOn(GetDay(3), 0);
        var source = week.GetMealOn(GetDay(1), 0);
        await Assert.That(leftovers.Meal.Kind).IsEqualTo(PlannedMealKind.Leftovers);
        await Assert.That(leftovers.Meal.LeftoversOf).IsEqualTo(dalMeal);
        await Assert.That(leftovers.Meal.RecipeId).IsNull();
        await Assert.That(leftovers.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(source.Meal.Scale).IsEqualTo(new Rational(2, 1));
        await Assert.That(source.LeftoverIds).IsEquivalentTo([leftovers.Meal.Id]);
        await Assert.That(leftovers.EaterIds).IsEquivalentTo(week.Eaters.Select(e => e.Id));
    }

    [Test]
    public async Task Leftovers_without_a_source_scale_leave_the_source_as_it_was()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();

        await App.PlanLeftovers(sam, dalMeal, GetDay(3));

        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.Scale)
            .IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_source_scale_that_is_not_positive_is_refused_and_nothing_is_added()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();

        var zero = await App.PlanLeftovers(sam, dalMeal, GetDay(3), 0, 1);
        var half = await App.PlanLeftovers(sam, dalMeal, GetDay(3), 3, null);

        await Assert.That(zero.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That(half.HasError<PlannedMealScaleInvalid>()).IsTrue();
        var week = await App.Read(sam);
        await Assert.That(week.Meals.Count).IsEqualTo(1);
        await Assert.That(week.Meals[0].Meal.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Leftovers_before_their_meal_are_refused_and_the_source_keeps_its_scale()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();

        var refused = await App.PlanLeftovers(sam, dalMeal, GetDay(0), 2, 1);

        await Assert.That(refused.HasError<LeftoversBeforeSource>()).IsTrue();
        var week = await App.Read(sam);
        await Assert.That(week.Meals.Count).IsEqualTo(1);
        await Assert.That(week.Meals[0].Meal.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Leftovers_on_the_same_day_go_after_their_meal_and_cannot_be_reordered_before_it()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();
        await App.PlanLeftovers(sam, dalMeal, GetDay(1));
        var leftovers = (await App.Read(sam)).GetMealOn(GetDay(1), 1).Meal.Id;

        var refused = await App.Place(sam, leftovers, GetDay(1), 0);

        await Assert.That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.Id).IsEqualTo(dalMeal);
        await Assert
            .That(refused.Errors[0] is LeftoversBeforeSource { SourceMoved: false })
            .IsTrue();
    }

    [Test]
    public async Task Leftovers_move_to_a_later_day_but_not_an_earlier_one_and_the_source_cannot_move_after_them()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();
        await App.PlanLeftovers(sam, dalMeal, GetDay(3));
        var leftovers = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        var monday = await App.Place(sam, leftovers, GetDay(0), 0);
        var wednesday = await App.Place(sam, leftovers, GetDay(2), 0);
        var sourceToFriday = await App.Place(sam, dalMeal, GetDay(4), 0);

        await Assert.That(monday.HasError<LeftoversBeforeSource>()).IsTrue();
        await Assert.That(wednesday.IsSuccess).IsTrue();
        await Assert
            .That(sourceToFriday.Errors[0] is LeftoversBeforeSource { SourceMoved: true })
            .IsTrue();
        var week = await App.Read(sam);
        await Assert.That(week.GetMealOn(GetDay(2), 0).Meal.Id).IsEqualTo(leftovers);
        await Assert.That(week.GetMealOn(GetDay(1), 0).Meal.Id).IsEqualTo(dalMeal);
    }

    [Test]
    public async Task Removing_the_source_removes_its_leftovers_and_removing_leftovers_leaves_the_source()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();
        await App.PlanLeftovers(sam, dalMeal, GetDay(3), 2, 1);
        await App.PlanLeftovers(sam, dalMeal, GetDay(4));
        var first = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        await App.Remove(sam, first);
        var keptSource = await App.Read(sam);
        var removed = await App.Remove(sam, dalMeal);

        await Assert.That(keptSource.Meals.Count).IsEqualTo(2);
        await Assert
            .That(keptSource.GetMealOn(GetDay(1), 0).Meal.Scale)
            .IsEqualTo(new Rational(2, 1));
        await Assert.That(keptSource.GetMealOn(GetDay(1), 0).LeftoverIds!.Count).IsEqualTo(1);
        await Assert.That(removed.Value.Meals).IsEmpty();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Leftovers_of_eating_out_or_of_leftovers_are_refused()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();
        await App.PlanEatingOut(sam, GetDay(2));
        await App.PlanLeftovers(sam, dalMeal, GetDay(3));
        var eatingOut = await App.GetOnlyMealOnAsync(sam, GetDay(2));
        var leftovers = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        var ofEatingOut = await App.PlanLeftovers(sam, eatingOut, GetDay(4));
        var ofLeftovers = await App.PlanLeftovers(sam, leftovers, GetDay(4));

        await Assert.That(ofEatingOut.HasError<LeftoversSourceInvalid>()).IsTrue();
        await Assert.That(ofLeftovers.HasError<LeftoversSourceInvalid>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Leftovers_of_a_meal_the_week_does_not_have_are_not_found_even_from_another_week()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();

        var unknown = await App.PlanLeftovers(sam, Guid.NewGuid(), GetDay(3));
        var otherWeek = await App.PlanLeftovers(sam, dalMeal, NextWeek.AddDays(1), week: NextWeek);

        await Assert.That(unknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(otherWeek.HasError<NoSuchPlannedMeal>()).IsTrue();
    }

    [Test]
    public async Task Another_household_adding_leftovers_of_our_meal_gets_not_found_and_changes_nothing()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();
        var (_, alex) = await App.CreateTwoHouseholdsAsync();

        var refused = await App.PlanLeftovers(alex, dalMeal, GetDay(3), 2, 1);

        await Assert.That(refused.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That((await App.Read(alex)).Meals).IsEmpty();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.Scale)
            .IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Leftovers_of_a_deleted_recipe_say_the_recipe_is_gone_and_can_still_be_removed()
    {
        var (sam, dalMeal) = await PlanDalOnTuesdayAsync();
        await App.PlanLeftovers(sam, dalMeal, GetDay(3));
        var dalId = (await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.RecipeId!.Value;

        await App.Send<Result>(new DeleteRecipe(sam, dalId));

        var week = await App.Read(sam);
        var leftovers = week.GetMealOn(GetDay(3), 0);
        await Assert.That(leftovers.RecipeGone).IsTrue();
        await Assert.That(leftovers.Title).IsEqualTo("Dal");
        await Assert.That(week.GetMealOn(GetDay(1), 0).RecipeGone).IsTrue();
        await Assert.That((await App.Remove(sam, leftovers.Meal.Id)).IsSuccess).IsTrue();
    }

    [Test]
    public async Task Leftovers_that_name_no_meal_are_kept_on_a_day_before_any_recipe_meal()
    {
        var (sam, _) = await PlanDalOnTuesdayAsync();

        var added = await App.PlanUnlinkedLeftovers(sam, GetDay(0));

        var meal = (await App.Read(sam)).GetMealOn(GetDay(0), 0);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(meal.Meal.Kind).IsEqualTo(PlannedMealKind.Leftovers);
        await Assert.That(meal.Meal.LeftoversOf).IsNull();
    }
}
