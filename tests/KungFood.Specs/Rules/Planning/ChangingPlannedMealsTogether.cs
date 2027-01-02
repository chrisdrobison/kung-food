using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class ChangingPlannedMealsTogether
{
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();

    private static PlannedMealEdit MoveTo(PlannedMeal meal, int day) =>
        new(meal.Id, Day: GetDayOfWeek(day));

    private static WeekPlanBatchResult Apply(WeekPlan plan, params PlannedMealEdit[] edits) =>
        WeekPlanBatch.Apply(plan, edits, [], [Robin, Sam]);

    private static (Guid, PlannedMealProblem)[] GetRefused(WeekPlanBatchResult result) =>
        [.. result.Refusals.Select(r => (r.MealId, r.Problem))];

    private static PlannedMeal[] CreateMealsOn(int day, int count) =>
        [.. Enumerable.Range(0, count).Select(i => CreateRecipeMeal(GetDayOfWeek(day), $"M{i}"))];

    [Test]
    public async Task Two_meals_on_full_days_swap_days_and_each_goes_last_on_its_new_day()
    {
        var tuesday = CreateMealsOn(1, WeekPlanRules.MaxMealsPerDay);
        var thursday = CreateMealsOn(3, WeekPlanRules.MaxMealsPerDay);
        var plan = CreatePlan([.. tuesday, .. thursday]);

        var result = Apply(plan, MoveTo(tuesday[0], 3), MoveTo(thursday[0], 1));

        await Assert.That(result.Refusals).IsEmpty();
        var last = WeekPlanRules.MaxMealsPerDay - 1;
        await Assert
            .That(GetMealAt(result.Plan, GetDayOfWeek(3), last).Id)
            .IsEqualTo(tuesday[0].Id);
        await Assert
            .That(GetMealAt(result.Plan, GetDayOfWeek(1), last).Id)
            .IsEqualTo(thursday[0].Id);
    }

    [Test]
    public async Task A_day_left_with_too_many_meals_refuses_the_meals_moved_onto_it()
    {
        var full = CreateMealsOn(3, WeekPlanRules.MaxMealsPerDay);
        var soup = CreateRecipeMeal(GetDayOfWeek(1), "Soup");
        var plan = CreatePlan([.. full, soup]);

        var result = Apply(plan, MoveTo(soup, 3), new(full[0].Id, Scale: new Rational(2)));

        await Assert
            .That(GetRefused(result))
            .IsEquivalentTo([(soup.Id, PlannedMealProblem.DayFull)]);
    }

    [Test]
    public async Task A_removal_makes_room_for_a_meal_moved_in_the_same_batch()
    {
        var full = CreateMealsOn(3, WeekPlanRules.MaxMealsPerDay);
        var soup = CreateRecipeMeal(GetDayOfWeek(1), "Soup");
        var plan = CreatePlan([.. full, soup]);

        var result = WeekPlanBatch.Apply(plan, [MoveTo(soup, 3)], [full[0].Id], [Robin, Sam]);

        await Assert.That(result.Refusals).IsEmpty();
        await Assert.That(WeekPlanRules.Find(result.Plan, soup.Id)!.Day).IsEqualTo(GetDayOfWeek(3));
        await Assert
            .That(WeekPlanRules.CountMealsOn(result.Plan, GetDayOfWeek(3)))
            .IsEqualTo(WeekPlanRules.MaxMealsPerDay);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_meal_and_its_leftovers_move_onto_one_day_in_either_order_leftovers_last(
        bool leftoversFirst
    )
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var plan = CreatePlan(dal, leftovers);
        PlannedMealEdit[] edits = leftoversFirst
            ? [MoveTo(leftovers, 4), MoveTo(dal, 4)]
            : [MoveTo(dal, 4), MoveTo(leftovers, 4)];

        var result = Apply(plan, edits);

        await Assert.That(result.Refusals).IsEmpty();
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(4), 0).Id).IsEqualTo(dal.Id);
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(4), 1).Id).IsEqualTo(leftovers.Id);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_meal_moved_onto_the_day_of_its_leftovers_goes_directly_before_them(
        bool leftoversNamedWithTheirDay
    )
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var rice = CreateRecipeMeal(GetDayOfWeek(2), "Rice");
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2)) with { Position = 1 };
        var plan = CreatePlan(dal, rice, leftovers);
        PlannedMealEdit[] edits = leftoversNamedWithTheirDay
            ? [MoveTo(leftovers, 2), MoveTo(dal, 2)]
            : [MoveTo(dal, 2)];

        var result = Apply(plan, edits);

        await Assert.That(result.Refusals).IsEmpty();
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(2), 1).Id).IsEqualTo(dal.Id);
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(2), 2).Id).IsEqualTo(leftovers.Id);
    }

    [Test]
    public async Task A_meal_moved_onto_the_day_its_leftovers_move_away_from_goes_last()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var rice = CreateRecipeMeal(GetDayOfWeek(2), "Rice") with { Position = 1 };
        var plan = CreatePlan(dal, leftovers, rice);

        var result = Apply(plan, MoveTo(dal, 2), MoveTo(leftovers, 4));

        await Assert.That(result.Refusals).IsEmpty();
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(2), 0).Id).IsEqualTo(rice.Id);
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(2), 1).Id).IsEqualTo(dal.Id);
    }

    [Test]
    public async Task A_full_day_is_not_judged_while_an_entry_by_itself_cannot_be_made()
    {
        var full = CreateMealsOn(3, WeekPlanRules.MaxMealsPerDay);
        var soup = CreateRecipeMeal(GetDayOfWeek(1), "Soup");
        var gone = Guid.NewGuid();

        var result = Apply(
            CreatePlan([.. full, soup]),
            MoveTo(soup, 3),
            new(gone, Day: GetDayOfWeek(1))
        );

        await Assert
            .That(GetRefused(result))
            .IsEquivalentTo([(gone, PlannedMealProblem.NoSuchMeal)]);
    }

    [Test]
    public async Task Naming_the_eaters_still_in_the_household_changes_nothing_when_one_has_left()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal", eaters: [Sam, Guid.NewGuid(), Robin]);

        var result = Apply(CreatePlan(dal), new PlannedMealEdit(dal.Id, EaterIds: [Robin, Sam]));

        await Assert.That(result.Outcomes.Single().IsUnchanged).IsTrue();
    }

    [Test]
    public async Task Moving_a_meal_past_its_leftovers_or_leftovers_before_their_meal_refuses_only_that_pair()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var dalLeftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var soup = CreateRecipeMeal(GetDayOfWeek(3), "Soup");
        var soupLeftovers = CreateLeftoversMeal(soup, GetDayOfWeek(4));
        var pie = CreateRecipeMeal(GetDayOfWeek(0), "Pie");
        var plan = CreatePlan(dal, dalLeftovers, soup, soupLeftovers, pie);

        var result = Apply(plan, MoveTo(dal, 5), MoveTo(soupLeftovers, 0), MoveTo(pie, 6));

        await Assert
            .That(GetRefused(result))
            .IsEquivalentTo([
                (dal.Id, PlannedMealProblem.SourceAfterLeftovers),
                (soupLeftovers.Id, PlannedMealProblem.LeftoversBeforeSource),
            ]);
    }

    [Test]
    public async Task A_day_the_meal_is_already_on_moves_nothing_and_the_values_it_has_leave_it_unchanged()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal", eaters: [Sam, Robin], note: "soak");
        var plan = CreatePlan(dal, CreateRecipeMeal(GetDayOfWeek(1), "Rice"));

        var result = Apply(
            plan,
            new PlannedMealEdit(dal.Id, GetDayOfWeek(1), Rational.One, [Robin, Sam], true, "soak")
        );

        await Assert.That(result.Refusals).IsEmpty();
        await Assert.That(GetMealAt(result.Plan, GetDayOfWeek(1), 0).Id).IsEqualTo(dal.Id);
        await Assert.That(result.Outcomes.Single().IsUnchanged).IsTrue();
    }

    [Test]
    public async Task Only_what_an_edit_names_changes_and_a_null_note_removes_the_note()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal", eaters: [Sam, Robin], note: "soak");
        var pie = CreateRecipeMeal(GetDayOfWeek(2), "Pie", note: "keep");
        var plan = CreatePlan(dal, pie);

        var result = Apply(
            plan,
            new PlannedMealEdit(dal.Id, Scale: new Rational(3, 2)),
            new PlannedMealEdit(pie.Id, ChangesNote: true)
        );

        var changedDal = WeekPlanRules.Find(result.Plan, dal.Id)!;
        await Assert.That(changedDal.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(changedDal.Note).IsEqualTo("soak");
        await Assert
            .That(changedDal.EaterIds)
            .IsEquivalentTo([Sam, Robin], CollectionOrdering.Matching);
        await Assert.That(changedDal.Day).IsEqualTo(GetDayOfWeek(1));
        await Assert.That(WeekPlanRules.Find(result.Plan, pie.Id)!.Note).IsNull();
        await Assert.That(result.Outcomes.Any(o => o.IsUnchanged)).IsFalse();
    }

    [Test]
    public async Task Removing_a_meal_takes_its_leftovers_and_naming_them_too_is_no_mistake()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var plan = CreatePlan(dal, leftovers, CreateRecipeMeal(GetDayOfWeek(3), "Pie"));

        var result = WeekPlanBatch.Apply(plan, [], [dal.Id, leftovers.Id, dal.Id], [Robin, Sam]);

        await Assert.That(result.Refusals).IsEmpty();
        await Assert.That(result.Plan.Meals.Select(m => m.RecipeTitle!)).IsEquivalentTo(["Pie"]);
        await Assert
            .That(result.Outcomes.Select(o => (o.Before.Id, o.After)))
            .IsEquivalentTo([(dal.Id, (PlannedMeal?)null), (leftovers.Id, null)]);
    }

    [Test]
    public async Task Each_edit_that_cannot_be_made_is_refused_with_its_reason()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2));
        var outside = CreateRecipeMeal(GetDayOfWeek(3), "Pie");
        var empty = CreateRecipeMeal(GetDayOfWeek(3), "Rice");
        var twice = CreateRecipeMeal(GetDayOfWeek(3), "Soup");
        var eatingOut = CreateEatingOutMeal(GetDayOfWeek(4));
        var gone = CreateRecipeMeal(GetDayOfWeek(5), "Stew");
        var goneLeftovers = CreateLeftoversMeal(gone, GetDayOfWeek(6));
        var plan = CreatePlan(
            dal,
            leftovers,
            outside,
            empty,
            twice,
            eatingOut,
            gone,
            goneLeftovers
        );
        var unknown = Guid.NewGuid();
        var unknownRemoval = Guid.NewGuid();

        var result = WeekPlanBatch.Apply(
            plan,
            [
                new(leftovers.Id, Scale: new Rational(2)),
                new(outside.Id, Day: GetDayOfWeek(7)),
                new(empty.Id),
                MoveTo(twice, 4),
                MoveTo(twice, 5),
                new(eatingOut.Id, Scale: new Rational(2)),
                new(gone.Id, Scale: new Rational(2)),
                new(goneLeftovers.Id, ChangesNote: true),
                MoveTo(dal, 0) with
                {
                    MealId = unknown,
                },
            ],
            [gone.Id, unknownRemoval],
            [Robin, Sam]
        );

        await Assert
            .That(GetRefused(result))
            .IsEquivalentTo([
                (leftovers.Id, PlannedMealProblem.NotRecipeMeal),
                (outside.Id, PlannedMealProblem.DayOutsideWeek),
                (empty.Id, PlannedMealProblem.NothingToChange),
                (twice.Id, PlannedMealProblem.NamedTwice),
                (eatingOut.Id, PlannedMealProblem.NotRecipeMeal),
                (gone.Id, PlannedMealProblem.AlsoRemoved),
                (goneLeftovers.Id, PlannedMealProblem.AlsoRemoved),
                (unknown, PlannedMealProblem.NoSuchMeal),
                (unknownRemoval, PlannedMealProblem.NoSuchMeal),
            ]);
    }

    [Test]
    public async Task The_list_is_out_of_step_after_a_removal_or_a_new_scale_of_a_meal_put_on_it()
    {
        PlannedMeal CreateShopped(string title, int scale = 1) =>
            CreateRecipeMeal(GetDayOfWeek(1), title, scale: new Rational(scale)) with
            {
                ShoppedScale = Rational.One,
            };
        var rescaled = CreateShopped("Rescaled");
        var backToShopped = CreateShopped("Back", 2);
        var moved = CreateShopped("Moved", 2);
        var removed = CreateShopped("Removed");
        var never = CreateRecipeMeal(GetDayOfWeek(1), "Never");
        var plan = CreatePlan(rescaled, backToShopped, moved, removed, never);

        var result = WeekPlanBatch.Apply(
            plan,
            [
                new(rescaled.Id, Scale: new Rational(2)),
                new(backToShopped.Id, Scale: Rational.One),
                MoveTo(moved, 2),
                new(never.Id, Scale: new Rational(2)),
            ],
            [removed.Id],
            [Robin, Sam]
        );

        await Assert
            .That(
                result
                    .Outcomes.Where(o => o.IsShoppingListOutOfStep)
                    .Select(o => o.Before.RecipeTitle!)
            )
            .IsEquivalentTo(["Rescaled", "Removed"]);
    }

    [Test]
    public async Task The_eaters_to_check_are_those_an_edit_adds_with_the_recipe_they_would_eat()
    {
        Eater[] roster = [new(Sam, "Sam", null, []), new(Robin, "Robin", null, [])];
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal", eaters: [Sam]);
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(2)) with { EaterIds = [Sam] };
        var pie = CreateRecipeMeal(GetDayOfWeek(3), "Pie", eaters: [Sam, Robin]);
        var eatingOut = CreateEatingOutMeal(GetDayOfWeek(4));
        var plan = CreatePlan(dal, leftovers, pie, eatingOut);
        var result = Apply(
            plan,
            new PlannedMealEdit(leftovers.Id, GetDayOfWeek(5), EaterIds: [Sam, Robin]),
            new PlannedMealEdit(pie.Id, EaterIds: [Robin]),
            new PlannedMealEdit(eatingOut.Id, EaterIds: [Robin])
        );

        var added = WeekPlanBatch.ListAddedEaters(plan, result.Outcomes, roster);

        var only = added.Single();
        await Assert.That(only.MealId).IsEqualTo(leftovers.Id);
        await Assert.That(only.Meal.RecipeId).IsEqualTo(dal.RecipeId!.Value);
        await Assert.That(only.Meal.Day).IsEqualTo(GetDayOfWeek(5));
        await Assert.That(only.Meal.Eaters.Select(e => e.Name)).IsEquivalentTo(["Robin"]);
    }

    [Test]
    public async Task Leftovers_that_name_no_meal_move_before_any_recipe_meal()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(2), "Dal");
        var leftovers = CreateUnlinkedLeftoversMeal(GetDayOfWeek(4));
        var plan = CreatePlan(dal, leftovers);

        var result = Apply(plan, MoveTo(leftovers, 0), MoveTo(dal, 5));

        await Assert.That(result.Refusals).IsEmpty();
        await Assert
            .That(WeekPlanRules.Find(result.Plan, leftovers.Id)!.Day)
            .IsEqualTo(GetDayOfWeek(0));
    }
}
