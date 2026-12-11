using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class ChangingAndMovingPlannedMeals
{
    [Test]
    public async Task Changing_who_is_eating_and_the_scale_shows_on_the_day()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var changed = await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, meal.Id, 3, 2, [robin.Id], "  Less spice  ")
        );

        var shown = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(changed.IsSuccess).IsTrue();
        await Assert.That(shown.Meal.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(shown.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(shown.Everyone).IsFalse();
        await Assert.That(shown.Meal.Note).IsEqualTo("Less spice");
        await Assert.That(shown.Meal.Day).IsEqualTo(Day(1));
    }

    [Test]
    public async Task A_change_that_leaves_out_the_eaters_and_the_scale_means_everyone_at_one()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1), 2, 1, [robin.Id], "Hot");
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, meal.Id, null, null, null, null)
        );

        var shown = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(shown.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(shown.Everyone).IsTrue();
        await Assert.That(shown.Meal.Note).IsNull();
    }

    [Test]
    public async Task A_change_with_a_scale_that_is_not_positive_or_eaters_who_are_not_in_the_household_is_refused_and_keeps_the_meal_as_it_was()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1), 2, 1);
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var zero = await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, meal.Id, 0, 1, null, null)
        );
        var stranger = await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, meal.Id, 1, 1, [Guid.NewGuid()], null)
        );

        await Assert.That(zero.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That(stranger.HasError<PlannedMealEatersInvalid>()).IsTrue();
        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Meal.Scale)
            .IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task An_eating_out_meal_keeps_its_scale_at_one_whatever_a_change_sends()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await PlanEatingOut(system, sam, Day(2));
        var meal = MealOn(await Read(system, sam), Day(2), 0).Meal;

        await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, meal.Id, 4, 1, null, "Date night")
        );

        var shown = MealOn(await Read(system, sam), Day(2), 0);
        await Assert.That(shown.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(shown.Meal.Note).IsEqualTo("Date night");
    }

    [Test]
    public async Task Moving_a_meal_from_Tuesday_to_Friday_takes_it_off_Tuesday_and_puts_it_last_on_Friday()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var soup = await MakeRecipe(system, sam, "Soup");
        var pie = await MakeRecipe(system, sam, "Pie");
        var bread = await MakeRecipe(system, sam, "Bread");
        await PlanRecipe(system, sam, soup, Day(1));
        await PlanRecipe(system, sam, pie, Day(1));
        await PlanRecipe(system, sam, bread, Day(4));
        var soupMeal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var moved = await Place(system, sam, soupMeal.Id, Day(4), 99);

        var view = await Read(system, sam);
        await Assert.That(moved.IsSuccess).IsTrue();
        await Assert
            .That(TitlesOn(view, Day(1)))
            .IsEquivalentTo(["Pie"], CollectionOrdering.Matching);
        await Assert
            .That(TitlesOn(view, Day(4)))
            .IsEquivalentTo(["Bread", "Soup"], CollectionOrdering.Matching);
        await Assert.That(PositionsOn(view, Day(1))).IsEquivalentTo([0]);
        await Assert.That(PositionsOn(view, Day(4))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task Moving_a_meal_to_the_first_place_of_another_day_puts_it_before_the_others()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var soup = await MakeRecipe(system, sam, "Soup");
        var bread = await MakeRecipe(system, sam, "Bread");
        await PlanRecipe(system, sam, soup, Day(1));
        await PlanRecipe(system, sam, bread, Day(3));
        var soupMeal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        await Place(system, sam, soupMeal.Id, Day(3), 0);

        await Assert
            .That(TitlesOn(await Read(system, sam), Day(3)))
            .IsEquivalentTo(["Soup", "Bread"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Reordering_two_meals_of_a_day_swaps_them_and_keeps_the_positions_dense()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var soup = await MakeRecipe(system, sam, "Soup");
        var bread = await MakeRecipe(system, sam, "Bread");
        var pie = await MakeRecipe(system, sam, "Pie");
        await PlanRecipe(system, sam, soup, Day(1));
        await PlanRecipe(system, sam, bread, Day(1));
        await PlanRecipe(system, sam, pie, Day(1));
        var first = MealOn(await Read(system, sam), Day(1), 0).Meal;

        await Place(system, sam, first.Id, Day(1), 1);
        var afterOne = await Read(system, sam);
        await Place(system, sam, first.Id, Day(1), 2);
        var afterTwo = await Read(system, sam);
        await Place(system, sam, first.Id, Day(1), 0);
        var afterThree = await Read(system, sam);

        await Assert
            .That(TitlesOn(afterOne, Day(1)))
            .IsEquivalentTo(["Bread", "Soup", "Pie"], CollectionOrdering.Matching);
        await Assert
            .That(TitlesOn(afterTwo, Day(1)))
            .IsEquivalentTo(["Bread", "Pie", "Soup"], CollectionOrdering.Matching);
        await Assert
            .That(TitlesOn(afterThree, Day(1)))
            .IsEquivalentTo(["Soup", "Bread", "Pie"], CollectionOrdering.Matching);
        await Assert.That(PositionsOn(afterTwo, Day(1))).IsEquivalentTo([0, 1, 2]);
    }

    [Test]
    public async Task A_meal_cannot_be_moved_outside_its_week_or_to_a_position_below_zero()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await PlanEatingOut(system, sam, Day(1));
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var outside = await Place(system, sam, meal.Id, NextWeek, 0);
        var below = await Place(system, sam, meal.Id, Day(2), -1);

        await Assert
            .That(outside.Errors.OfType<PlannedPlaceInvalid>().Single().DayOutsideWeek)
            .IsTrue();
        await Assert
            .That(below.Errors.OfType<PlannedPlaceInvalid>().Single().DayOutsideWeek)
            .IsFalse();
        await Assert.That(MealOn(await Read(system, sam), Day(1), 0).Meal.Id).IsEqualTo(meal.Id);
    }

    [Test]
    public async Task A_meal_cannot_be_moved_to_a_full_day_but_can_be_reordered_within_one()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        for (var meal = 0; meal < WeekPlanRules.MaxMealsPerDay; meal++)
            await PlanEatingOut(system, sam, Day(4));
        await PlanEatingOut(system, sam, Day(1));
        var stray = MealOn(await Read(system, sam), Day(1), 0).Meal;
        var inFullDay = MealOn(await Read(system, sam), Day(4), 0).Meal;

        var moved = await Place(system, sam, stray.Id, Day(4), 0);
        var reordered = await Place(system, sam, inFullDay.Id, Day(4), 5);

        await Assert.That(moved.HasError<PlanDayFull>()).IsTrue();
        await Assert.That(reordered.IsSuccess).IsTrue();
        await Assert.That(MealOn(await Read(system, sam), Day(1), 0).Meal.Id).IsEqualTo(stray.Id);
    }

    [Test]
    public async Task Removing_a_meal_closes_the_gap_in_its_day()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var soup = await MakeRecipe(system, sam, "Soup");
        var bread = await MakeRecipe(system, sam, "Bread");
        var pie = await MakeRecipe(system, sam, "Pie");
        await PlanRecipe(system, sam, soup, Day(1));
        await PlanRecipe(system, sam, bread, Day(1));
        await PlanRecipe(system, sam, pie, Day(1));
        var middle = MealOn(await Read(system, sam), Day(1), 1).Meal;

        var removed = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam.Caller, Week, middle.Id)
        );

        var view = await Read(system, sam);
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert
            .That(TitlesOn(view, Day(1)))
            .IsEquivalentTo(["Soup", "Pie"], CollectionOrdering.Matching);
        await Assert.That(PositionsOn(view, Day(1))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task Changing_moving_or_removing_a_meal_that_is_not_planned_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var missing = Guid.NewGuid();

        var changed = await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, missing, null, null, null, null)
        );
        var moved = await Place(system, sam, missing, Day(2), 0);
        var removed = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam.Caller, Week, missing)
        );

        await Assert.That(changed.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(moved.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(removed.HasError<NoSuchPlannedMeal>()).IsTrue();
    }
}
