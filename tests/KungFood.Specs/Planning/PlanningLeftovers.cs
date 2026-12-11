using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Specs.Imports;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class PlanningLeftovers
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam, Guid DalMeal)> DalOnTuesday()
    {
        var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");
        await PlanRecipe(system, sam, dal, Day(1));
        return (system, sam, MealOn(await Read(system, sam), Day(1), 0).Meal.Id);
    }

    [Test]
    public async Task Leftovers_on_thursday_name_the_meal_and_its_day_and_the_offered_scale_raises_the_source()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;

        var planned = await PlanLeftovers(system, sam, dalMeal, Day(3), 2, 1);

        await Assert.That(planned.IsSuccess).IsTrue();
        var week = await Read(system, sam);
        var leftovers = MealOn(week, Day(3), 0);
        var source = MealOn(week, Day(1), 0);
        await Assert.That(leftovers.Meal.Kind).IsEqualTo(PlannedMealKind.Leftovers);
        await Assert.That(leftovers.Meal.LeftoversOf).IsEqualTo(dalMeal);
        await Assert.That(leftovers.Meal.RecipeId).IsNull();
        await Assert.That(leftovers.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(leftovers.Title).IsEqualTo("Dal");
        await Assert.That(leftovers.RecipeId).IsEqualTo(source.Meal.RecipeId);
        await Assert.That(leftovers.SourceDay).IsEqualTo(Day(1));
        await Assert.That(leftovers.RecipeGone).IsFalse();
        await Assert.That(source.Meal.Scale).IsEqualTo(new Rational(2, 1));
        await Assert.That(source.LeftoverIds).IsEquivalentTo([leftovers.Meal.Id]);
        await Assert.That(leftovers.EaterIds).IsEquivalentTo(week.Eaters.Select(e => e.Id));
    }

    [Test]
    public async Task Leftovers_without_a_source_scale_leave_the_source_as_it_was()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;

        await PlanLeftovers(system, sam, dalMeal, Day(3));

        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Meal.Scale)
            .IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_source_scale_that_is_not_positive_is_refused_and_nothing_is_added()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;

        var zero = await PlanLeftovers(system, sam, dalMeal, Day(3), 0, 1);
        var half = await PlanLeftovers(system, sam, dalMeal, Day(3), 3, null);

        await Assert.That(zero.HasError<PlannedMealScaleInvalid>()).IsTrue();
        await Assert.That(half.HasError<PlannedMealScaleInvalid>()).IsTrue();
        var week = await Read(system, sam);
        await Assert.That(week.Meals.Count).IsEqualTo(1);
        await Assert.That(week.Meals[0].Meal.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Leftovers_before_their_meal_are_refused_on_an_earlier_day_and_nothing_changes()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;

        var refused = await PlanLeftovers(system, sam, dalMeal, Day(0), 2, 1);

        await Assert.That(refused.HasError<LeftoversBeforeSource>()).IsTrue();
        var week = await Read(system, sam);
        await Assert.That(week.Meals.Count).IsEqualTo(1);
        await Assert.That(week.Meals[0].Meal.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Leftovers_on_the_same_day_go_after_their_meal_and_cannot_be_reordered_before_it()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanLeftovers(system, sam, dalMeal, Day(1));
        var leftovers = MealOn(await Read(system, sam), Day(1), 1).Meal;

        var refused = await Place(system, sam, leftovers.Id, Day(1), 0);

        await Assert.That(MealOn(await Read(system, sam), Day(1), 0).Meal.Id).IsEqualTo(dalMeal);
        await Assert.That(refused.HasError<LeftoversBeforeSource>()).IsTrue();
        await Assert
            .That(refused.Errors[0] is LeftoversBeforeSource { SourceMoved: false })
            .IsTrue();
    }

    [Test]
    public async Task Leftovers_move_to_a_later_day_but_not_to_an_earlier_one_and_the_source_cannot_move_after_them()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        var leftovers = MealOn(await Read(system, sam), Day(3), 0).Meal;

        var monday = await Place(system, sam, leftovers.Id, Day(0), 0);
        var wednesday = await Place(system, sam, leftovers.Id, Day(2), 0);
        var sourceToFriday = await Place(system, sam, dalMeal, Day(4), 0);

        await Assert.That(monday.HasError<LeftoversBeforeSource>()).IsTrue();
        await Assert.That(wednesday.IsSuccess).IsTrue();
        await Assert
            .That(sourceToFriday.Errors[0] is LeftoversBeforeSource { SourceMoved: true })
            .IsTrue();
        var week = await Read(system, sam);
        await Assert.That(MealOn(week, Day(2), 0).Meal.Id).IsEqualTo(leftovers.Id);
        await Assert.That(MealOn(week, Day(1), 0).Meal.Id).IsEqualTo(dalMeal);
    }

    [Test]
    public async Task A_source_cannot_move_between_two_of_its_leftovers_on_one_day_nor_after_the_last()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanLeftovers(system, sam, dalMeal, Day(1));
        await PlanLeftovers(system, sam, dalMeal, Day(1));

        var between = await Place(system, sam, dalMeal, Day(1), 1);
        var last = await Place(system, sam, dalMeal, Day(1), 9);

        await Assert.That(between.HasError<LeftoversBeforeSource>()).IsTrue();
        await Assert.That(last.HasError<LeftoversBeforeSource>()).IsTrue();
        await Assert.That(TitlesOn(await Read(system, sam), Day(1)).Length).IsEqualTo(3);
        await Assert.That(MealOn(await Read(system, sam), Day(1), 0).Meal.Id).IsEqualTo(dalMeal);
    }

    [Test]
    public async Task One_meal_can_have_two_leftovers_and_the_source_lists_them()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;

        await PlanLeftovers(system, sam, dalMeal, Day(3));
        await PlanLeftovers(system, sam, dalMeal, Day(2));

        var week = await Read(system, sam);
        var source = MealOn(week, Day(1), 0);
        await Assert.That(source.LeftoverIds!.Count).IsEqualTo(2);
        await Assert.That(source.LeftoverIds![0]).IsEqualTo(MealOn(week, Day(2), 0).Meal.Id);
    }

    [Test]
    public async Task Removing_the_source_removes_its_leftovers_and_closes_the_gaps()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        var rice = await MakeRecipe(system, sam, "Rice");
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        await PlanRecipe(system, sam, rice, Day(3));
        await PlanRecipe(system, sam, rice, Day(1));
        var before = await Read(system, sam);
        await Assert.That(WeekPlanRules.LeftoversCount(Plan(before), dalMeal)).IsEqualTo(2);

        var removed = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam.Caller, Week, dalMeal)
        );

        await Assert.That(removed.IsSuccess).IsTrue();
        var week = await Read(system, sam);
        await Assert.That(week.Meals.Count).IsEqualTo(2);
        await Assert.That(PositionsOn(week, Day(1))).IsEquivalentTo([0]);
        await Assert.That(PositionsOn(week, Day(3))).IsEquivalentTo([0]);
        await Assert.That(TitlesOn(week, Day(3))).IsEquivalentTo(["Rice"]);
    }

    [Test]
    public async Task Removing_leftovers_leaves_their_source()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanLeftovers(system, sam, dalMeal, Day(3), 2, 1);
        var leftovers = MealOn(await Read(system, sam), Day(3), 0).Meal.Id;

        await system.Send<Result<WeekPlanView>>(new RemovePlannedMeal(sam.Caller, Week, leftovers));

        var week = await Read(system, sam);
        await Assert.That(week.Meals.Count).IsEqualTo(1);
        await Assert.That(week.Meals[0].LeftoverIds).IsEmpty();
        await Assert.That(week.Meals[0].Meal.Scale).IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task Leftovers_of_a_deleted_recipe_say_the_recipe_is_gone_and_can_still_be_removed()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        var dalId = MealOn(await Read(system, sam), Day(1), 0).Meal.RecipeId!.Value;

        await system.Send<Result>(new KungFood.Application.Recipes.DeleteRecipe(sam.Caller, dalId));

        var week = await Read(system, sam);
        var leftovers = MealOn(week, Day(3), 0);
        await Assert.That(leftovers.RecipeGone).IsTrue();
        await Assert.That(leftovers.Title).IsEqualTo("Dal");
        await Assert.That(MealOn(week, Day(1), 0).RecipeGone).IsTrue();
        var removed = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam.Caller, Week, leftovers.Meal.Id)
        );
        await Assert.That(removed.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Leftovers_of_eating_out_or_of_leftovers_are_refused()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanEatingOut(system, sam, Day(2));
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        var week = await Read(system, sam);
        var eatingOut = MealOn(week, Day(2), 0).Meal.Id;
        var leftovers = MealOn(week, Day(3), 0).Meal.Id;

        var ofEatingOut = await PlanLeftovers(system, sam, eatingOut, Day(4));
        var ofLeftovers = await PlanLeftovers(system, sam, leftovers, Day(4));

        await Assert.That(ofEatingOut.HasError<LeftoversSourceInvalid>()).IsTrue();
        await Assert.That(ofLeftovers.HasError<LeftoversSourceInvalid>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Leftovers_of_a_meal_the_week_does_not_have_are_refused_as_not_found_even_from_another_week()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;

        var unknown = await PlanLeftovers(system, sam, Guid.NewGuid(), Day(3));
        var otherWeek = await system.Send<Result<WeekPlanView>>(
            new AddPlannedMeal(
                sam.Caller,
                NextWeek,
                NextWeek.AddDays(1),
                PlannedMealKind.Leftovers,
                null,
                null,
                null,
                null,
                null,
                dalMeal
            )
        );

        await Assert.That(unknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(otherWeek.HasError<NoSuchPlannedMeal>()).IsTrue();
    }

    [Test]
    public async Task Another_household_adding_leftovers_of_our_meal_gets_not_found()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var dal = await MakeRecipe(system, sam, "Dal");
        await PlanRecipe(system, sam, dal, Day(1));
        var dalMeal = MealOn(await Read(system, sam), Day(1), 0).Meal.Id;

        var refused = await PlanLeftovers(system, alex, dalMeal, Day(3), 2, 1);

        await Assert.That(refused.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That((await Read(system, alex)).Meals).IsEmpty();
        await Assert
            .That(MealOn(await Read(system, sam), Day(1), 0).Meal.Scale)
            .IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_leftovers_meal_with_a_recipe_or_a_recipe_meal_with_a_source_is_refused()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        var recipeId = MealOn(await Read(system, sam), Day(1), 0).Meal.RecipeId;

        Task<Result<WeekPlanView>> Add(
            PlannedMealKind kind,
            Guid? recipe,
            Guid? of,
            long? raised
        ) =>
            system.Send<Result<WeekPlanView>>(
                new AddPlannedMeal(
                    sam.Caller,
                    Week,
                    Day(3),
                    kind,
                    recipe,
                    null,
                    null,
                    null,
                    null,
                    of,
                    raised,
                    raised
                )
            );

        var withRecipe = await Add(PlannedMealKind.Leftovers, recipeId, dalMeal, null);
        var withoutSource = await Add(PlannedMealKind.Leftovers, null, null, null);
        var recipeWithSource = await Add(PlannedMealKind.Recipe, recipeId, dalMeal, null);
        var outWithRaise = await Add(PlannedMealKind.EatingOut, null, null, 2);

        await Assert.That(withRecipe.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That(withoutSource.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That(recipeWithSource.HasError<PlannedMealKindInvalid>()).IsTrue();
        await Assert.That(outWithRaise.HasError<PlannedMealKindInvalid>()).IsTrue();
    }

    [Test]
    public async Task Leftovers_take_eaters_and_a_note_and_can_be_changed_with_the_scale_staying_one()
    {
        var (system, sam, dalMeal) = await DalOnTuesday();
        await using var _ = system;
        await PlanLeftovers(system, sam, dalMeal, Day(3));
        var leftovers = MealOn(await Read(system, sam), Day(3), 0);

        await system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(sam.Caller, Week, leftovers.Meal.Id, 5, 1, null, "Packed lunch")
        );

        var changed = MealOn(await Read(system, sam), Day(3), 0).Meal;
        await Assert.That(changed.Note).IsEqualTo("Packed lunch");
        await Assert.That(changed.Scale).IsEqualTo(Rational.One);
        await Assert.That(changed.LeftoversOf).IsEqualTo(dalMeal);
    }

    private static WeekPlan Plan(WeekPlanView view) =>
        new(view.Monday, [.. view.Meals.Select(m => m.Meal)]);
}
