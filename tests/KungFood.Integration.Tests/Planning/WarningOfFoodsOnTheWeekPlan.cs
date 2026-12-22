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

    private async Task<(Caller Sam, Guid Robin)> CreateHouseholdWithRobinAsync()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await SetEaterFoodsAsync(
            sam,
            sam.AccountId,
            new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)
        );
        await SetEaterFoodsAsync(
            sam,
            robin.Id,
            new EaterFoodExclusion("mushroom", FoodExclusionKind.Avoids)
        );
        return (sam, robin.Id);
    }

    private Task SetEaterFoodsAsync(Caller who, Guid eaterId, params EaterFoodExclusion[] foods) =>
        App.Send<Result<Eater>>(new SetEaterFoods(who, eaterId, foods));

    private Task<Recipe> CreateSatayAsync(Caller who) =>
        App.CreateRecipeAsync(who, "Satay", "1/2 cup peanuts", "1 lb mushrooms", "2 apples");

    private static string[] GetWarningWords(PlannedMealView meal) =>
        [.. meal.FoodConflicts.Select(c => $"{c.Kind} {c.FoodId} {c.EaterName}")];

    [Test]
    public async Task A_recipe_meal_names_the_foods_of_its_eaters_and_only_theirs()
    {
        var (sam, robin) = await CreateHouseholdWithRobinAsync();
        var satay = await CreateSatayAsync(sam);

        var everyone = await App.Plan(sam, satay, GetDay(1));
        var onlyRobin = await App.Plan(sam, satay, GetDay(2), eaters: [robin]);
        var apples = await App.CreateRecipeAsync(sam, "Apples", "2 apples");
        var plain = await App.Plan(sam, apples, GetDay(3));

        var meal = everyone.Value.GetMealOn(GetDay(1), 0);
        await Assert.That(GetWarningWords(meal).Length).IsEqualTo(2);
        await Assert.That(meal.FoodConflicts[0].Kind).IsEqualTo(FoodExclusionKind.Allergy);
        await Assert.That(meal.FoodConflicts[0].FoodId).IsEqualTo("peanut");
        await Assert.That(meal.FoodConflicts[0].LineIds.Count).IsEqualTo(1);
        await Assert
            .That(GetWarningWords(onlyRobin.Value.GetMealOn(GetDay(2), 0)).Single())
            .Contains("mushroom");
        await Assert.That(plain.Value.GetMealOn(GetDay(3), 0).FoodConflicts).IsEmpty();
    }

    [Test]
    public async Task Another_households_foods_never_count()
    {
        var (sam, _) = await CreateHouseholdWithRobinAsync();
        var (_, alex) = await App.CreateTwoHouseholdsAsync();
        await App.Plan(alex, await CreateSatayAsync(alex), GetDay(1));
        await App.Plan(sam, await CreateSatayAsync(sam), GetDay(1));

        var week = await App.Read(alex);

        await Assert.That(week.Meals.Single().FoodConflicts).IsEmpty();
        await Assert
            .That((await App.Read(sam)).GetMealOn(GetDay(1), 0).FoodConflicts.Count)
            .IsEqualTo(2);
    }

    [Test]
    public async Task Every_answer_that_carries_a_week_carries_the_warnings()
    {
        var (sam, _) = await CreateHouseholdWithRobinAsync();
        var satay = await CreateSatayAsync(sam);
        var apple = await App.CreateRecipeAsync(sam, "Apples", "2 apples");
        var added = await App.Plan(sam, satay, GetDay(0));
        var meal = added.Value.GetMealOn(GetDay(0), 0).Meal;
        var appleMeal = (await App.Plan(sam, apple, GetDay(4))).Value.GetMealOn(GetDay(4), 0).Meal;
        var answers = new Dictionary<string, WeekPlanView>
        {
            ["add"] = added.Value,
            ["change"] = (await App.Change(sam, meal.Id, null, null, [sam.AccountId], null)).Value,
            ["place"] = (await App.Place(sam, meal.Id, GetDay(2), 0)).Value,
            ["skip"] = (
                await App.Send<Result<WeekPlanView>>(
                    new SetPlannedMealSkipped(sam, Week, meal.Id, true, GetDay(5))
                )
            ).Value,
            ["accept"] = (
                await App.Send<Result<WeekPlanView>>(
                    new AcceptWeekProposal(sam, Week, [new ProposalPick(GetDay(6), apple.Id)])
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
            await Assert
                .That(week.Meals.Any(m => m.RecipeId == satay.Id && m.FoodConflicts.Count > 0))
                .IsTrue()
                .Because(name);
        }
    }

    [Test]
    public async Task A_meal_warns_of_a_food_of_a_recipe_its_recipe_links_to()
    {
        var (sam, _) = await CreateHouseholdWithRobinAsync();
        var sauce = await App.CreateRecipeAsync(sam, "Peanut sauce", "1/2 cup peanuts");
        var satay = await App.CreateLinkingRecipeAsync(sam, "Satay", "1 cup dipping sauce", sauce);

        var week = (await App.Plan(sam, satay, GetDay(1))).Value;

        var warning = week.GetMealOn(GetDay(1), 0).FoodConflicts.Single();
        await Assert.That(warning.FoodId).IsEqualTo("peanut");
        await Assert.That(warning.LineIds).IsEquivalentTo([satay.IngredientGroups[0].Lines[0].Id]);
    }
}
