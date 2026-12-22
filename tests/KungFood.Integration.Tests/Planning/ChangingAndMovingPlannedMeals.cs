using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class ChangingAndMovingPlannedMeals
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Changing_who_is_eating_the_scale_and_the_note_is_kept()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var changed = await App.Change(sam, meal, 3, 2, [robin.Id], "  Less spice  ");

        var shown = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(changed.IsSuccess).IsTrue();
        await Assert.That(shown.Meal.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(shown.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(shown.Everyone).IsFalse();
        await Assert.That(shown.Meal.Note).IsEqualTo("Less spice");
    }

    [Test]
    public async Task A_change_that_leaves_out_the_eaters_and_the_scale_means_everyone_at_one()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1), 2, 1, [robin.Id], "Hot");
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        await App.Change(sam, meal, null, null, null, null);

        var shown = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(shown.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(shown.Everyone).IsTrue();
        await Assert.That(shown.Meal.Note).IsNull();
    }

    [Test]
    public async Task A_change_with_a_bad_scale_or_eaters_or_note_is_refused_and_keeps_the_meal_as_it_was()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1), 2, 1);
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var zero = await App.Change(sam, meal, 0, 1, null, null);
        var stranger = await App.Change(sam, meal, 1, 1, [Guid.NewGuid()], null);
        var note = await App.Change(sam, meal, 1, 1, null, new string('x', 201));

        await Assert.That(zero.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That(stranger.HasError<PlannedMealEatersInvalid>()).IsTrue();
        await Assert.That(note.HasError<PlannedMealNoteTooLong>()).IsTrue();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.Scale)
            .IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task Moving_a_meal_to_another_day_shows_in_the_week_read_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var bread = await App.CreateRecipeAsync(sam, "Bread");
        await App.Plan(sam, soup, GetDay(1));
        await App.Plan(sam, bread, GetDay(4));
        var soupMeal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var moved = await App.Place(sam, soupMeal, GetDay(4), 0);

        var view = await App.Read(sam);
        await Assert.That(moved.IsSuccess).IsTrue();
        await Assert.That(view.GetTitlesOn(GetDay(1))).IsEmpty();
        await Assert
            .That(view.GetTitlesOn(GetDay(4)))
            .IsEquivalentTo(["Soup", "Bread"], CollectionOrdering.Matching);
        await Assert.That(view.GetPositionsOn(GetDay(4))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task A_meal_cannot_be_moved_outside_its_week_or_to_a_position_below_zero()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.PlanEatingOut(sam, GetDay(1));
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var outside = await App.Place(sam, meal, NextWeek, 0);
        var below = await App.Place(sam, meal, GetDay(2), -1);

        await Assert
            .That(outside.Errors.OfType<PlannedPlaceInvalid>().Single().DayOutsideWeek)
            .IsTrue();
        await Assert
            .That(below.Errors.OfType<PlannedPlaceInvalid>().Single().DayOutsideWeek)
            .IsFalse();
        await Assert.That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.Id).IsEqualTo(meal);
    }

    [Test]
    public async Task A_meal_cannot_be_moved_to_a_full_day_but_can_be_reordered_within_one()
    {
        var sam = await App.CreateHouseholdAsync();
        for (var meal = 0; meal < WeekPlanRules.MaxMealsPerDay; meal++)
            await App.PlanEatingOut(sam, GetDay(4));
        await App.PlanEatingOut(sam, GetDay(1));
        var stray = await App.GetOnlyMealOnAsync(sam, GetDay(1));
        var inFullDay = await App.GetOnlyMealOnAsync(sam, GetDay(4));

        var moved = await App.Place(sam, stray, GetDay(4), 0);
        var reordered = await App.Place(sam, inFullDay, GetDay(4), 5);

        await Assert.That(moved.HasError<PlanDayFull>()).IsTrue();
        await Assert.That(reordered.IsSuccess).IsTrue();
        await Assert.That((await App.Read(sam)).GetMealOn(GetDay(1), 0).Meal.Id).IsEqualTo(stray);
    }

    [Test]
    public async Task Removing_a_meal_takes_it_off_the_week()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var bread = await App.CreateRecipeAsync(sam, "Bread");
        await App.Plan(sam, soup, GetDay(1));
        await App.Plan(sam, bread, GetDay(1));
        var first = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var removed = await App.Remove(sam, first);

        var view = await App.Read(sam);
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(view.GetTitlesOn(GetDay(1))).IsEquivalentTo(["Bread"]);
        await Assert.That(view.GetPositionsOn(GetDay(1))).IsEquivalentTo([0]);
    }

    [Test]
    public async Task Changing_moving_or_removing_a_meal_that_is_not_planned_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var missing = Guid.NewGuid();

        var changed = await App.Change(sam, missing, null, null, null, null);
        var moved = await App.Place(sam, missing, GetDay(2), 0);
        var removed = await App.Remove(sam, missing);

        await Assert.That(changed.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(moved.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(removed.HasError<NoSuchPlannedMeal>()).IsTrue();
    }
}
