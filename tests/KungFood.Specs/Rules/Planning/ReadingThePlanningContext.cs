using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Planning;

public class ReadingThePlanningContext
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static readonly Eater Ana = new(Guid.NewGuid(), "Ana", Guid.NewGuid(), []);
    private static readonly Eater Ben = new(Guid.NewGuid(), "Ben", null, []);

    private static readonly FoodCatalogue Catalogue = new([
        new Food("spinach", "Spinach", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("rice", "Rice", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("peanut", "Peanut", [], FoodCategory.NutOrSeed, FoodAisle.NutsAndDriedFruit),
    ]);

    private static DateOnly GetDaysAgo(int daysBeforeToday) => Today.AddDays(-daysBeforeToday);

    private static RecipeListing CreateRecipe(string title, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), title, DateTimeOffset.UnixEpoch);

    private static RecipeEaterVerdict CreateVerdict(
        RecipeListing recipe,
        Eater eater,
        Verdict verdict,
        DateOnly on
    ) => new(recipe.Id, eater.Id, verdict, on);

    private static PantryStock CreateStock(
        string food,
        StockState state = StockState.Have,
        DateOnly? useBy = null
    ) => new(Guid.NewGuid(), food, state, null, useBy);

    private static HouseholdPantry CreatePantry(params PantryStock[][] locations) =>
        new([.. locations.Select(s => new PantryLocation(Guid.NewGuid(), "Place", s))]);

    private static PlanningContext Read(
        IReadOnlyList<RecipeListing>? recipes = null,
        IReadOnlyList<RecipeLastCooked>? lastCooked = null,
        IReadOnlyList<RecipeEaterVerdict>? verdicts = null,
        HouseholdPantry? pantry = null,
        IReadOnlyList<RecipeTagCount>? tags = null,
        IReadOnlyList<Eater>? eaters = null,
        IReadOnlyList<PlannedMeal>? meals = null
    ) =>
        PlanningContextRules.From(
            new PlanningContextFacts(
                new WeekPlan(Monday, meals ?? []),
                Today,
                eaters ?? [Ben, Ana],
                recipes ?? [],
                lastCooked ?? [],
                verdicts ?? [],
                pantry ?? HouseholdPantry.Empty,
                Catalogue,
                tags ?? []
            )
        );

    private static RecipeLastCooked CreateLastCooked(RecipeListing recipe, DateOnly on) =>
        new(recipe.Id, on);

    [Test]
    public async Task Eaters_come_by_name_with_the_names_of_the_foods_they_keep_off()
    {
        var ben = new Eater(Ben.Id, "Ben", null, [DietaryFlag.Vegetarian])
        {
            FoodExclusions = [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)],
        };

        var context = Read(eaters: [ben, Ana]);

        await Assert
            .That(context.Eaters.Select(e => e.Name))
            .IsEquivalentTo(["Ana", "Ben"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(context.Eaters[1].FoodExclusions.Single().FoodName).IsEqualTo("Peanut");
    }

    [Test]
    public async Task Recipes_come_newest_last_cooked_first_and_a_tie_goes_by_title()
    {
        var old = CreateRecipe("Dal");
        var recent = CreateRecipe("Soup");
        var tiedB = CreateRecipe("Beans");
        var tiedA = CreateRecipe("Aubergine");

        var context = Read(
            [old, recent, tiedB, tiedA],
            [
                CreateLastCooked(old, GetDaysAgo(15)),
                CreateLastCooked(recent, GetDaysAgo(6)),
                CreateLastCooked(tiedB, GetDaysAgo(6)),
                CreateLastCooked(tiedA, GetDaysAgo(6)),
            ]
        );

        await Assert
            .That(context.Recipes.Select(r => r.Title))
            .IsEquivalentTo(
                ["Aubergine", "Beans", "Soup", "Dal"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(context.Recipes[3].LastCookedOn).IsEqualTo(GetDaysAgo(15));
    }

    [Test]
    public async Task A_recipe_that_is_gone_or_never_cooked_is_left_out()
    {
        var kept = CreateRecipe("Dal");
        var neverCooked = CreateRecipe("Stew");
        var gone = CreateRecipe("Gone", Guid.NewGuid());

        var context = Read(
            [kept, neverCooked],
            [CreateLastCooked(kept, GetDaysAgo(2)), new RecipeLastCooked(gone.Id, GetDaysAgo(1))]
        );

        await Assert.That(context.Recipes.Select(r => r.Title)).IsEquivalentTo(["Dal"]);
        await Assert.That(context.MoreCooked).IsEqualTo(0);
    }

    [Test]
    public async Task Forty_recipes_are_listed_and_the_rest_are_counted()
    {
        var recipes = Enumerable.Range(0, 45).Select(i => CreateRecipe($"Recipe {i:00}")).ToList();
        var last = recipes.Select((r, i) => CreateLastCooked(r, GetDaysAgo(i))).ToList();

        var context = Read(recipes, last);

        await Assert.That(context.Recipes.Count).IsEqualTo(40);
        await Assert.That(context.MoreCooked).IsEqualTo(5);
        await Assert.That(context.Recipes[0].Title).IsEqualTo("Recipe 00");
        await Assert.That(context.Recipes[39].Title).IsEqualTo("Recipe 39");
    }

    [Test]
    public async Task Each_eaters_newest_verdict_is_shown_with_its_day_and_the_older_one_is_not()
    {
        var dal = CreateRecipe("Dal");

        var context = Read(
            [dal],
            [CreateLastCooked(dal, GetDaysAgo(2))],
            [
                CreateVerdict(dal, Ana, Verdict.Refused, GetDaysAgo(2)),
                CreateVerdict(dal, Ana, Verdict.Loved, GetDaysAgo(9)),
                CreateVerdict(dal, Ben, Verdict.Liked, GetDaysAgo(9)),
            ]
        );

        var verdicts = context.Recipes.Single().Verdicts;
        await Assert.That(verdicts.Select(v => v.EaterId)).IsEquivalentTo([Ana.Id, Ben.Id]);
        await Assert.That(verdicts[0].Verdict).IsEqualTo(Verdict.Refused);
        await Assert.That(verdicts[0].CookedOn).IsEqualTo(GetDaysAgo(2));
        await Assert.That(verdicts[1].Verdict).IsEqualTo(Verdict.Liked);
    }

    [Test]
    public async Task A_verdict_of_someone_who_is_not_an_eater_is_left_out()
    {
        var dal = CreateRecipe("Dal");
        var stranger = new Eater(Guid.NewGuid(), "Zed", null, []);

        var context = Read(
            [dal],
            [CreateLastCooked(dal, GetDaysAgo(2))],
            [CreateVerdict(dal, stranger, Verdict.Loved, GetDaysAgo(2))]
        );

        await Assert.That(context.Recipes.Single().Verdicts).IsEmpty();
    }

    [Test]
    public async Task Whoever_refused_a_recipe_at_both_of_their_last_two_verdicts_is_named_and_whoever_refused_once_is_not()
    {
        var dal = CreateRecipe("Dal");

        var context = Read(
            [dal],
            [CreateLastCooked(dal, GetDaysAgo(2))],
            [
                CreateVerdict(dal, Ben, Verdict.Refused, GetDaysAgo(2)),
                CreateVerdict(dal, Ben, Verdict.Refused, GetDaysAgo(9)),
                CreateVerdict(dal, Ana, Verdict.Refused, GetDaysAgo(2)),
                CreateVerdict(dal, Ana, Verdict.Loved, GetDaysAgo(9)),
            ]
        );

        await Assert.That(context.Recipes.Single().RefusedTwiceBy).IsEquivalentTo([Ben.Id]);
    }

    [Test]
    public async Task Open_days_are_the_days_from_today_on_with_no_meal()
    {
        var meal = new PlannedMeal(
            Guid.NewGuid(),
            Monday.AddDays(3),
            0,
            PlannedMealKind.EatingOut,
            null,
            null,
            Rational.One,
            [],
            null
        );

        var context = Read(meals: [meal]);

        await Assert
            .That(context.OpenDays)
            .IsEquivalentTo([
                Monday.AddDays(2),
                Monday.AddDays(4),
                Monday.AddDays(5),
                Monday.AddDays(6),
            ]);
    }

    [Test]
    public async Task Pantry_foods_with_a_use_by_come_first_soonest_first_then_the_rest_by_name_and_out_foods_are_left_out()
    {
        var pantry = CreatePantry(
            [
                CreateStock("rice"),
                CreateStock("milk", StockState.Out),
                CreateStock("spinach", useBy: Today.AddDays(1)),
            ],
            [
                CreateStock("spinach", StockState.Low, Today.AddDays(5)),
                CreateStock("peanut", useBy: Today),
            ]
        );

        var context = Read(pantry: pantry);

        await Assert
            .That(context.Pantry.Select(f => f.Name))
            .IsEquivalentTo(
                ["Peanut", "Spinach", "Rice"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(context.Pantry[1].UseBy).IsEqualTo(Today.AddDays(1));
        await Assert.That(context.Pantry[2].UseBy).IsNull();
    }

    [Test]
    public async Task A_food_is_low_only_when_no_location_has_it_as_have_and_a_past_date_is_no_date()
    {
        var pantry = CreatePantry(
            [
                CreateStock("rice", StockState.Low),
                CreateStock("spinach", StockState.Low, Today.AddDays(-1)),
            ],
            [CreateStock("rice"), CreateStock("peanut", StockState.Low)]
        );

        var context = Read(pantry: pantry);

        var byName = context.Pantry.ToDictionary(f => f.Name);
        await Assert.That(byName["Rice"].Low).IsFalse();
        await Assert.That(byName["Peanut"].Low).IsTrue();
        await Assert.That(byName["Spinach"].Low).IsTrue();
        await Assert.That(byName["Spinach"].UseBy).IsNull();
    }

    [Test]
    public async Task A_hundred_foods_are_listed_and_the_rest_are_counted()
    {
        var foods = Enumerable.Range(0, 105).Select(i => $"food-{i:000}").ToList();
        var pantry = CreatePantry([.. foods.Select(f => CreateStock(f))]);

        var context = Read(pantry: pantry);

        await Assert.That(context.Pantry.Count).IsEqualTo(100);
        await Assert.That(context.MorePantry).IsEqualTo(5);
        await Assert.That(context.Pantry[0].FoodId).IsEqualTo("food-000");
    }

    [Test]
    public async Task Tags_come_most_used_first_and_fifty_are_listed()
    {
        var tags = Enumerable
            .Range(0, 55)
            .Select(i => new RecipeTagCount($"tag-{i:00}", 1))
            .ToList();
        tags.Add(new RecipeTagCount("soup", 9));

        var context = Read(tags: tags);

        await Assert.That(context.Tags.Count).IsEqualTo(50);
        await Assert.That(context.Tags[0].Label).IsEqualTo("soup");
        await Assert.That(context.Tags[1].Label).IsEqualTo("tag-00");
    }
}
