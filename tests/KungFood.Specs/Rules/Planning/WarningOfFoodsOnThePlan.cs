using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class WarningOfFoodsOnThePlan
{
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", Guid.NewGuid(), [])
    {
        FoodExclusions = [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)],
    };

    private static readonly Eater Robin = new(Guid.NewGuid(), "Robin", null, [])
    {
        FoodExclusions = [new EaterFoodExclusion("mushroom", FoodExclusionKind.Avoids)],
    };

    private static readonly Guid PeanutLine = Guid.NewGuid();
    private static readonly Guid MushroomLine = Guid.NewGuid();
    private static readonly Guid AppleLine = Guid.NewGuid();

    private static readonly IReadOnlyList<LineFood> SatayFoods =
    [
        new(PeanutLine, CreateFood("peanut", "Peanut")),
        new(MushroomLine, CreateFood("mushroom", "Mushroom")),
        new(AppleLine, CreateFood("apple", "Apple")),
    ];

    private static Food CreateFood(string id, string name) =>
        new(id, name, [], FoodCategory.Vegetable, FoodAisle.Produce);

    private static PlannedMeal CreateSatayMeal(DateOnly day, params Eater[] eating) =>
        CreateRecipeMeal(day, "Satay", eaters: [.. eating.Select(e => e.Id)]);

    private static WeekPlanView Read(WeekPlan plan, params Eater[] roster)
    {
        var recipeIds = plan
            .Meals.Where(m => m.RecipeId is not null)
            .Select(m => m.RecipeId!.Value);
        return WeekPlanRules.BuildView(
            plan,
            roster.Length == 0 ? [Sam, Robin] : roster,
            recipeIds
                .Distinct()
                .ToDictionary(
                    id => id,
                    id => new RecipeListing(id, "Satay", DateTimeOffset.UnixEpoch)
                ),
            new Dictionary<Guid, CookLogEntry>(),
            recipeIds.Distinct().ToDictionary(id => id, _ => SatayFoods)
        );
    }

    private static string[] GetWarningWords(PlannedMealView meal) =>
        [.. meal.FoodConflicts.Select(c => $"{c.Kind} {c.FoodId} {c.EaterName}")];

    [Test]
    public async Task A_recipe_meal_names_each_eater_of_the_meal_allergies_first()
    {
        var view = Read(CreatePlan(CreateSatayMeal(GetDayOfWeek(1), Sam, Robin)));

        var meal = view.Meals.Single();
        await Assert
            .That(GetWarningWords(meal))
            .IsEquivalentTo(
                ["Allergy peanut Sam", "Avoids mushroom Robin"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(meal.FoodConflicts[0].LineIds).IsEquivalentTo([PeanutLine]);
    }

    [Test]
    public async Task An_eater_who_is_not_on_the_meal_does_not_warn()
    {
        var view = Read(CreatePlan(CreateSatayMeal(GetDayOfWeek(1), Robin)));

        await Assert
            .That(GetWarningWords(view.Meals.Single()))
            .IsEquivalentTo(["Avoids mushroom Robin"]);
    }

    [Test]
    public async Task Leftovers_warn_for_their_own_eaters_from_the_recipe_of_the_meal_they_are_of()
    {
        var source = CreateSatayMeal(GetDayOfWeek(1), Sam, Robin);
        var leftovers = CreateLeftoversMeal(source, GetDayOfWeek(3)) with { EaterIds = [Robin.Id] };

        var view = Read(CreatePlan(source, leftovers));

        await Assert.That(GetWarningWords(view.Meals[1])).IsEquivalentTo(["Avoids mushroom Robin"]);
        await Assert.That(view.Meals[0].FoodConflicts.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Eating_out_never_warns()
    {
        var out_ = CreateEatingOutMeal(GetDayOfWeek(2)) with { EaterIds = [Sam.Id, Robin.Id] };

        await Assert.That(Read(CreatePlan(out_)).Meals.Single().FoodConflicts).IsEmpty();
    }

    [Test]
    public async Task A_meal_whose_recipe_is_gone_never_warns()
    {
        var source = CreateSatayMeal(GetDayOfWeek(1), Sam, Robin);
        var plan = CreatePlan(source, CreateLeftoversMeal(source, GetDayOfWeek(3)));

        var view = WeekPlanRules.BuildView(
            plan,
            [Sam, Robin],
            new Dictionary<Guid, RecipeListing>(),
            new Dictionary<Guid, CookLogEntry>(),
            new Dictionary<Guid, IReadOnlyList<LineFood>> { [source.RecipeId!.Value] = SatayFoods }
        );

        await Assert.That(view.Meals.All(m => m.RecipeGone)).IsTrue();
        await Assert.That(view.Meals.All(m => m.FoodConflicts.Count == 0)).IsTrue();
    }

    [Test]
    public async Task An_eater_removed_from_the_household_does_not_warn()
    {
        var view = Read(CreatePlan(CreateSatayMeal(GetDayOfWeek(1), Sam, Robin)), Sam);

        await Assert
            .That(GetWarningWords(view.Meals.Single()))
            .IsEquivalentTo(["Allergy peanut Sam"]);
    }

    [Test]
    public async Task Changing_who_eats_changes_the_warnings()
    {
        var meal = CreateSatayMeal(GetDayOfWeek(1), Sam, Robin);
        var plan = CreatePlan(meal);

        var onlySam = WeekPlanRules.Change(plan, meal.Id, meal.Scale, [Sam.Id], null)!;
        var onlyRobin = WeekPlanRules.Change(plan, meal.Id, meal.Scale, [Robin.Id], null)!;

        await Assert
            .That(GetWarningWords(Read(onlySam).Meals.Single()))
            .IsEquivalentTo(["Allergy peanut Sam"]);
        await Assert
            .That(GetWarningWords(Read(onlyRobin).Meals.Single()))
            .IsEquivalentTo(["Avoids mushroom Robin"]);
    }

    [Test]
    public async Task Nobody_keeping_a_food_means_no_warning()
    {
        var sam = new Eater(Sam.Id, "Sam", Sam.AccountId, []);

        var view = Read(CreatePlan(CreateSatayMeal(GetDayOfWeek(1), sam)), sam);

        await Assert.That(view.Meals.Single().FoodConflicts).IsEmpty();
    }
}
