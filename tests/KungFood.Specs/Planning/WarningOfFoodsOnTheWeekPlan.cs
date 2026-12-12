using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class WarningOfFoodsOnTheWeekPlan
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam, Guid Robin)> HouseholdAsync()
    {
        var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        await Set(system, sam, sam.AccountId, Allergy("peanut"));
        await Set(system, sam, robin.Id, Avoids("mushroom"));
        return (system, sam, robin.Id);
    }

    private static async Task<Recipe> Wrote(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        params string[] lines
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineDraft(
                                    l,
                                    null,
                                    null,
                                    null,
                                    null,
                                    null
                                )),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;

    private static Task<Recipe> Satay(SpecSystem system, SignedUpAccount who) =>
        Wrote(system, who, "Satay", "1/2 cup peanuts", "1 lb mushrooms", "2 apples");

    private static Task Set(
        SpecSystem system,
        SignedUpAccount who,
        Guid eaterId,
        params EaterFoodExclusion[] foods
    ) => system.Send<Result<Eater>>(new SetEaterFoods(who.Caller, eaterId, foods));

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    private static string[] Words(PlannedMealView meal) =>
        [.. meal.FoodConflicts.Select(c => $"{c.Kind} {c.FoodId} {c.EaterName}")];

    private static Task<Result<WeekPlanView>> Change(
        SpecSystem system,
        SignedUpAccount who,
        Guid mealId,
        params Guid[] eaters
    ) =>
        system.Send<Result<WeekPlanView>>(
            new ChangePlannedMeal(who.Caller, Week, mealId, null, null, eaters, null)
        );

    [Test]
    public async Task A_recipe_meal_names_each_eater_of_the_meal_allergies_first()
    {
        var (system, sam, _) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);

        var planned = await PlanRecipe(system, sam, satay, Day(1));

        var meal = MealOn(planned.Value, Day(1), 0);
        await Assert
            .That(Words(meal))
            .IsEquivalentTo(["Allergy peanut Sam", "Avoids mushroom Robin"]);
        await Assert.That(meal.FoodConflicts[0].Kind).IsEqualTo(FoodExclusionKind.Allergy);
        await Assert.That(meal.FoodConflicts[0].LineIds.Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_eater_who_is_not_on_the_meal_does_not_warn()
    {
        var (system, sam, robin) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);

        var planned = await PlanRecipe(system, sam, satay, Day(1), eaters: [robin]);

        await Assert
            .That(Words(MealOn(planned.Value, Day(1), 0)))
            .IsEquivalentTo(["Avoids mushroom Robin"]);
    }

    [Test]
    public async Task Changing_the_eaters_of_a_meal_changes_the_warnings_in_the_answer()
    {
        var (system, sam, robin) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);
        var meal = MealOn((await PlanRecipe(system, sam, satay, Day(1))).Value, Day(1), 0).Meal;

        var onlySam = await Change(system, sam, meal.Id, sam.AccountId);
        var onlyRobin = await Change(system, sam, meal.Id, robin);

        await Assert
            .That(Words(MealOn(onlySam.Value, Day(1), 0)))
            .IsEquivalentTo(["Allergy peanut Sam"]);
        await Assert
            .That(Words(MealOn(onlyRobin.Value, Day(1), 0)))
            .IsEquivalentTo(["Avoids mushroom Robin"]);
        await Assert.That(Words(MealOn(await Read(system, sam), Day(1), 0)).Length).IsEqualTo(1);
    }

    [Test]
    public async Task Leftovers_warn_for_their_own_eaters_from_the_recipe_of_the_meal_they_are_of()
    {
        var (system, sam, robin) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);
        var source = MealOn((await PlanRecipe(system, sam, satay, Day(1))).Value, Day(1), 0).Meal;
        var leftovers = MealOn(
            (await PlanLeftovers(system, sam, source.Id, Day(3))).Value,
            Day(3),
            0
        );

        var changed = await Change(system, sam, leftovers.Meal.Id, robin);

        var week = changed.Value;
        await Assert.That(Words(MealOn(week, Day(3), 0))).IsEquivalentTo(["Avoids mushroom Robin"]);
        await Assert.That(Words(MealOn(week, Day(1), 0)).Length).IsEqualTo(2);
    }

    [Test]
    public async Task Eating_out_and_a_meal_whose_recipe_is_gone_never_warn()
    {
        var (system, sam, _) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);
        var source = MealOn((await PlanRecipe(system, sam, satay, Day(1))).Value, Day(1), 0).Meal;
        await PlanLeftovers(system, sam, source.Id, Day(3));
        await PlanEatingOut(system, sam, Day(2));
        await system.Send<Result>(new DeleteRecipe(sam.Caller, satay.Id));

        var week = await Read(system, sam);

        await Assert.That(MealOn(week, Day(1), 0).RecipeGone).IsTrue();
        await Assert.That(week.Meals.All(m => m.FoodConflicts.Count == 0)).IsTrue();
        await Assert.That(week.HouseholdAvoidsFoods).IsTrue();
    }

    [Test]
    public async Task An_eater_removed_from_the_household_does_not_warn()
    {
        var (system, sam, robin) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);
        await PlanRecipe(system, sam, satay, Day(1));
        await system.Send<Result>(new RemoveEater(sam.Caller, robin));

        var week = await Read(system, sam);

        await Assert.That(Words(MealOn(week, Day(1), 0))).IsEquivalentTo(["Allergy peanut Sam"]);
    }

    [Test]
    public async Task The_week_says_whether_any_current_eater_keeps_any_food()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var satay = await Satay(system, sam);
        await PlanRecipe(system, sam, satay, Day(1));

        var before = await Read(system, sam);
        await Set(system, sam, sam.AccountId, Avoids("mushroom"));
        var after = await Read(system, sam);
        var empty = await Read(system, sam, NextWeek);

        await Assert.That(before.HouseholdAvoidsFoods).IsFalse();
        await Assert.That(before.Meals.All(m => m.FoodConflicts.Count == 0)).IsTrue();
        await Assert.That(after.HouseholdAvoidsFoods).IsTrue();
        await Assert.That(empty.HouseholdAvoidsFoods).IsTrue();
    }

    [Test]
    public async Task Another_households_foods_never_count()
    {
        var (system, sam, _) = await HouseholdAsync();
        await using var _s = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var satay = await Satay(system, alex);
        await PlanRecipe(system, alex, satay, Day(1));
        await PlanRecipe(system, sam, await Satay(system, sam), Day(1));

        var week = await Read(system, alex);

        await Assert.That(week.HouseholdAvoidsFoods).IsFalse();
        await Assert.That(week.Meals.Single().FoodConflicts).IsEmpty();
        await Assert.That(Words(MealOn(await Read(system, sam), Day(1), 0)).Length).IsEqualTo(2);
    }

    [Test]
    public async Task Every_answer_that_carries_a_week_carries_the_warnings()
    {
        var (system, sam, _) = await HouseholdAsync();
        await using var _s = system;
        var satay = await Satay(system, sam);
        var apple = await Wrote(system, sam, "Apples", "2 apples");
        var added = await PlanRecipe(system, sam, satay, Day(0));
        var meal = MealOn(added.Value, Day(0), 0).Meal;
        var appleMeal = MealOn(
            (await PlanRecipe(system, sam, apple, Day(4))).Value,
            Day(4),
            0
        ).Meal;
        var answers = new Dictionary<string, WeekPlanView>
        {
            ["add"] = added.Value,
            ["change"] = (await Change(system, sam, meal.Id, sam.AccountId)).Value,
            ["place"] = (await Place(system, sam, meal.Id, Day(2), 0)).Value,
            ["skip"] = (
                await system.Send<Result<WeekPlanView>>(
                    new SkipPlannedMeal(sam.Caller, Week, meal.Id, true, Day(5))
                )
            ).Value,
            ["accept"] = (
                await system.Send<Result<WeekPlanView>>(
                    new AcceptWeekProposal(sam.Caller, Week, [new ProposalPick(Day(6), satay.Id)])
                )
            ).Value,
            ["shopping"] = (
                await system.Send<Result<WeekAddedToShoppingList>>(
                    new AddWeekToShoppingList(sam.Caller, Week, [meal.Id])
                )
            )
                .Value
                .Week,
            ["remove"] = (
                await system.Send<Result<WeekPlanView>>(
                    new RemovePlannedMeal(sam.Caller, Week, appleMeal.Id)
                )
            ).Value,
        };

        foreach (var (name, week) in answers.Where(a => a.Key != "remove"))
        {
            await Assert.That(week.HouseholdAvoidsFoods).IsTrue().Because(name);
            await Assert
                .That(week.Meals.Any(m => m.RecipeId == satay.Id && m.FoodConflicts.Count > 0))
                .IsTrue()
                .Because(name);
        }
        await Assert
            .That(
                answers["remove"]
                    .Meals.Any(m => m.RecipeId == satay.Id && m.FoodConflicts.Count > 0)
            )
            .IsTrue();
    }
}
