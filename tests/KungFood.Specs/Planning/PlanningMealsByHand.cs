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

public class PlanningMealsByHand
{
    [Test]
    public async Task A_week_nobody_planned_reads_as_an_empty_week()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var view = await Read(system, sam);

        await Assert.That(view.Monday).IsEqualTo(Week);
        await Assert.That(view.Meals).IsEmpty();
        await Assert.That(view.Eaters.Select(e => e.Name)).IsEquivalentTo(["Sam"]);
    }

    [Test]
    public async Task A_recipe_added_to_Tuesday_shows_its_title_its_scale_and_every_eater_and_is_still_there_on_reading_again()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        var chili = await MakeRecipe(system, sam, "Chili");

        var added = await PlanRecipe(system, sam, chili, Day(1));

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(meal.Title).IsEqualTo("Chili");
        await Assert.That(meal.Meal.RecipeId).IsEqualTo(chili.Id);
        await Assert.That(meal.Meal.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(meal.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(meal.Everyone).IsTrue();
        await Assert.That(meal.EaterIds).IsEquivalentTo([sam.AccountId, robin.Id]);
        await Assert.That(meal.RecipeGone).IsFalse();
    }

    [Test]
    public async Task A_meal_is_put_at_the_end_of_its_day()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var soup = await MakeRecipe(system, sam, "Soup");
        var bread = await MakeRecipe(system, sam, "Bread");

        await PlanRecipe(system, sam, soup, Day(2));
        await PlanRecipe(system, sam, bread, Day(2));

        var view = await Read(system, sam);
        await Assert
            .That(TitlesOn(view, Day(2)))
            .IsEquivalentTo(["Soup", "Bread"], CollectionOrdering.Matching);
        await Assert.That(PositionsOn(view, Day(2))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task A_recipe_planned_at_twice_its_scale_keeps_the_exact_scale()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");

        await PlanRecipe(system, sam, chili, Day(3), 2, 1);
        await PlanRecipe(system, sam, chili, Day(3), 3, 2);

        var view = await Read(system, sam);
        await Assert.That(MealOn(view, Day(3), 0).Meal.Scale).IsEqualTo(new Rational(2, 1));
        await Assert.That(MealOn(view, Day(3), 1).Meal.Scale).IsEqualTo(new Rational(3, 2));
    }

    [Test]
    [Arguments(0L, 1L)]
    [Arguments(-1L, 2L)]
    [Arguments(1L, 0L)]
    [Arguments(1L, null)]
    [Arguments(null, 3L)]
    [Arguments(1_000_001L, 1L)]
    public async Task A_scale_that_is_not_a_positive_exact_number_is_refused_and_plans_nothing(
        long? numerator,
        long? denominator
    )
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");

        var added = await PlanRecipe(system, sam, chili, Day(1), numerator, denominator);

        await Assert.That(added.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Eating_out_on_Wednesday_has_no_recipe_and_no_title()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var added = await PlanEatingOut(system, sam, Day(2), "  Pizza place  ");

        var meal = MealOn(await Read(system, sam), Day(2), 0);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(meal.Meal.Kind).IsEqualTo(PlannedMealKind.EatingOut);
        await Assert.That(meal.Meal.RecipeId).IsNull();
        await Assert.That(meal.Title).IsNull();
        await Assert.That(meal.RecipeGone).IsFalse();
        await Assert.That(meal.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(meal.Meal.Note).IsEqualTo("Pizza place");
    }

    [Test]
    public async Task A_recipe_meal_with_no_recipe_or_an_eating_out_meal_with_one_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");

        var noRecipe = await system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                sam.Caller,
                Week,
                Day(1),
                PlannedMealKind.Recipe,
                null,
                null,
                null,
                null,
                null
            )
        );
        var outWithRecipe = await system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                sam.Caller,
                Week,
                Day(1),
                PlannedMealKind.EatingOut,
                chili.Id,
                null,
                null,
                null,
                null
            )
        );

        await Assert.That(noRecipe.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That(outWithRecipe.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_note_is_trimmed_and_one_over_the_limit_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");

        var tooLong = await PlanRecipe(
            system,
            sam,
            chili,
            Day(1),
            note: new string('x', WeekPlanRules.NoteMaxLength + 1)
        );
        var fits = await PlanRecipe(
            system,
            sam,
            chili,
            Day(1),
            note: "  " + new string('x', WeekPlanRules.NoteMaxLength) + " "
        );

        await Assert.That(tooLong.HasError<PlannedMealNoteTooLong>()).IsTrue();
        await Assert.That(fits.IsSuccess).IsTrue();
        await Assert
            .That((await Read(system, sam)).Meals.Single().Meal.Note!.Length)
            .IsEqualTo(WeekPlanRules.NoteMaxLength);
    }

    [Test]
    public async Task Only_the_chosen_eaters_eat_and_the_meal_says_it_is_not_everyone()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        var chili = await MakeRecipe(system, sam, "Chili");

        await PlanRecipe(system, sam, chili, Day(1), eaters: [robin.Id]);

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(meal.Everyone).IsFalse();
    }

    [Test]
    public async Task Eaters_who_are_none_unknown_or_named_twice_are_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");

        var none = await PlanRecipe(system, sam, chili, Day(1), eaters: []);
        var unknown = await PlanRecipe(system, sam, chili, Day(1), eaters: [Guid.NewGuid()]);
        var twice = await PlanRecipe(
            system,
            sam,
            chili,
            Day(1),
            eaters: [sam.AccountId, sam.AccountId]
        );

        await Assert
            .That(none.Errors.OfType<PlannedMealEatersInvalid>().Single().Problem)
            .IsEqualTo(PlannedMealEatersProblem.Empty);
        await Assert
            .That(unknown.Errors.OfType<PlannedMealEatersInvalid>().Single().Problem)
            .IsEqualTo(PlannedMealEatersProblem.Unknown);
        await Assert
            .That(twice.Errors.OfType<PlannedMealEatersInvalid>().Single().Problem)
            .IsEqualTo(PlannedMealEatersProblem.Repeated);
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task An_eater_who_leaves_the_household_stops_showing_on_the_meal()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));

        await system.Send<Result>(new RemoveEater(sam.Caller, robin.Id));

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.EaterIds).IsEquivalentTo([sam.AccountId]);
        await Assert.That(meal.Everyone).IsTrue();
    }

    [Test]
    public async Task A_day_outside_the_week_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");

        var before = await PlanRecipe(system, sam, chili, Week.AddDays(-1));
        var after = await PlanRecipe(system, sam, chili, NextWeek);
        var lastDay = await PlanRecipe(system, sam, chili, Day(6));

        await Assert.That(before.HasError<PlannedPlaceInvalid>()).IsTrue();
        await Assert.That(after.HasError<PlannedPlaceInvalid>()).IsTrue();
        await Assert.That(lastDay.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_week_named_by_a_day_that_is_not_a_Monday_is_refused_to_read_and_to_change()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        var tuesday = Day(1);

        var read = await system.Send<Result<WeekPlanView>>(new GetWeekPlan(sam.Caller, tuesday));
        var added = await PlanRecipe(system, sam, chili, tuesday, week: tuesday);

        await Assert
            .That(read.Errors.OfType<WeekInvalid>().Single().Problem)
            .IsEqualTo(WeekProblem.NotMonday);
        await Assert.That(added.HasError<WeekInvalid>()).IsTrue();
    }

    [Test]
    public async Task A_week_far_outside_the_dates_kept_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var read = await system.Send<Result<WeekPlanView>>(
            new GetWeekPlan(sam.Caller, DateOnly.MaxValue.AddDays(-DateOnly.MaxValue.DayNumber % 7))
        );

        await Assert.That(read.IsFailed).IsTrue();
    }

    [Test]
    public async Task A_day_holds_at_most_twelve_meals()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        for (var meal = 0; meal < WeekPlanRules.MaxMealsPerDay; meal++)
            await PlanEatingOut(system, sam, Day(4));

        var thirteenth = await PlanEatingOut(system, sam, Day(4));
        var otherDay = await PlanEatingOut(system, sam, Day(5));

        await Assert.That(thirteenth.HasError<PlanDayFull>()).IsTrue();
        await Assert.That(otherDay.IsSuccess).IsTrue();
        await Assert
            .That((await Read(system, sam)).Meals.Count(m => m.Meal.Day == Day(4)))
            .IsEqualTo(WeekPlanRules.MaxMealsPerDay);
    }
}
