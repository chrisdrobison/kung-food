using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class WarningOfFoodsOnTheWeekPlan
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller Sam, Guid Robin)> HouseholdAsync()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        await Set(sam, sam.AccountId, new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy));
        await Set(sam, robin.Id, new EaterFoodExclusion("mushroom", FoodExclusionKind.Avoids));
        return (sam, robin.Id);
    }

    private Task Set(Caller who, Guid eaterId, params EaterFoodExclusion[] foods) =>
        App.Send<Result<Eater>>(new SetEaterFoods(who, eaterId, foods));

    private Task<Recipe> Satay(Caller who) =>
        App.Recipe(who, "Satay", "1/2 cup peanuts", "1 lb mushrooms", "2 apples");

    private static string[] Words(PlannedMealView meal) =>
        [.. meal.FoodConflicts.Select(c => $"{c.Kind} {c.FoodId} {c.EaterName}")];

    [Test]
    public async Task A_recipe_meal_names_the_foods_of_its_eaters_and_only_theirs()
    {
        var (sam, robin) = await HouseholdAsync();
        var satay = await Satay(sam);

        var everyone = await App.Plan(sam, satay, Day(1));
        var onlyRobin = await App.Plan(sam, satay, Day(2), eaters: [robin]);
        var apples = await App.Recipe(sam, "Apples", "2 apples");
        var plain = await App.Plan(sam, apples, Day(3));

        var meal = everyone.Value.MealOn(Day(1), 0);
        await Assert.That(Words(meal).Length).IsEqualTo(2);
        await Assert.That(meal.FoodConflicts[0].Kind).IsEqualTo(FoodExclusionKind.Allergy);
        await Assert.That(meal.FoodConflicts[0].FoodId).IsEqualTo("peanut");
        await Assert.That(meal.FoodConflicts[0].LineIds.Count).IsEqualTo(1);
        await Assert.That(Words(onlyRobin.Value.MealOn(Day(2), 0)).Single()).Contains("mushroom");
        await Assert.That(plain.Value.MealOn(Day(3), 0).FoodConflicts).IsEmpty();
        await Assert.That((await App.Read(sam)).HouseholdAvoidsFoods).IsTrue();
    }

    [Test]
    public async Task Another_households_foods_never_count()
    {
        var (sam, _) = await HouseholdAsync();
        var (_, alex) = await App.TwoHouseholdsAsync();
        await App.Plan(alex, await Satay(alex), Day(1));
        await App.Plan(sam, await Satay(sam), Day(1));

        var week = await App.Read(alex);

        await Assert.That(week.HouseholdAvoidsFoods).IsFalse();
        await Assert.That(week.Meals.Single().FoodConflicts).IsEmpty();
        await Assert.That((await App.Read(sam)).MealOn(Day(1), 0).FoodConflicts.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Every_answer_that_carries_a_week_carries_the_warnings()
    {
        var (sam, _) = await HouseholdAsync();
        var satay = await Satay(sam);
        var apple = await App.Recipe(sam, "Apples", "2 apples");
        var added = await App.Plan(sam, satay, Day(0));
        var meal = added.Value.MealOn(Day(0), 0).Meal;
        var appleMeal = (await App.Plan(sam, apple, Day(4))).Value.MealOn(Day(4), 0).Meal;
        var answers = new Dictionary<string, WeekPlanView>
        {
            ["add"] = added.Value,
            ["change"] = (await App.Change(sam, meal.Id, null, null, [sam.AccountId], null)).Value,
            ["place"] = (await App.Place(sam, meal.Id, Day(2), 0)).Value,
            ["skip"] = (
                await App.Send<Result<WeekPlanView>>(
                    new SkipPlannedMeal(sam, Week, meal.Id, true, Day(5))
                )
            ).Value,
            ["accept"] = (
                await App.Send<Result<WeekPlanView>>(
                    new AcceptWeekProposal(sam, Week, [new ProposalPick(Day(6), satay.Id)])
                )
            ).Value,
            ["shopping"] = (
                await App.Send<Result<WeekAddedToShoppingList>>(
                    new AddWeekToShoppingList(sam, Week, [meal.Id])
                )
            )
                .Value
                .Week,
            ["remove"] = (await App.Remove(sam, appleMeal.Id)).Value,
        };

        foreach (var (name, week) in answers)
        {
            await Assert.That(week.HouseholdAvoidsFoods).IsTrue().Because(name);
            await Assert
                .That(week.Meals.Any(m => m.RecipeId == satay.Id && m.FoodConflicts.Count > 0))
                .IsTrue()
                .Because(name);
        }
    }
}
