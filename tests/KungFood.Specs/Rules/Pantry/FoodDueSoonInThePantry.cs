using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class FoodDueSoonInThePantry
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static readonly FoodCatalogue Catalogue = new([
        new Food("yogurt", "Yogurt", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("buttermilk", "Buttermilk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("spinach", "Spinach", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings),
        new Food("lemon", "Lemon", [], FoodCategory.Fruit, FoodAisle.Produce),
    ]);

    private static readonly Guid Recipe = Guid.NewGuid();

    private static HouseholdPantry CreatePantry(
        params (string Food, StockState State, int? InDays)[] stock
    ) =>
        new([
            new PantryLocation(
                Guid.NewGuid(),
                "Fridge",
                [
                    .. stock.Select(s => new PantryStock(
                        Guid.NewGuid(),
                        s.Food,
                        s.State,
                        null,
                        s.InDays is { } d ? Today.AddDays(d) : null
                    )),
                ]
            ),
        ]);

    private static RecipePantryFit ComputeFit(HouseholdPantry pantry, params string[] lines) =>
        RecipePantryFit.AssessRecipe(
            [.. lines.Select(t => new RecipeLineText(Recipe, Guid.NewGuid(), t, null))],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            SimilarFoods.None,
            PantryRules.FindDueSoonFoods(pantry, Today)
        );

    [Test]
    public async Task A_food_is_due_soon_today_and_on_each_of_the_next_6_days_and_not_after()
    {
        var pantry = CreatePantry(
            ("yogurt", StockState.Have, 0),
            ("milk", StockState.Have, 6),
            ("spinach", StockState.Have, 7),
            ("lemon", StockState.Have, -1)
        );

        var due = PantryRules.FindDueSoonFoods(pantry, Today);

        await Assert.That(due.Keys).IsEquivalentTo(["yogurt", "milk"]);
        await Assert.That(due["yogurt"]).IsEqualTo(Today);
        await Assert.That(due["milk"]).IsEqualTo(Today.AddDays(6));
    }

    [Test]
    public async Task A_food_that_is_low_is_due_soon_and_one_that_is_out_is_not()
    {
        var pantry = CreatePantry(("yogurt", StockState.Low, 1), ("milk", StockState.Out, 1));

        await Assert
            .That(PantryRules.FindDueSoonFoods(pantry, Today).Keys)
            .IsEquivalentTo(["yogurt"]);
    }

    [Test]
    public async Task A_past_date_in_one_stock_gives_way_to_a_later_date_in_another()
    {
        var pantry = new HouseholdPantry([
            new PantryLocation(
                Guid.NewGuid(),
                "Fridge",
                [new(Guid.NewGuid(), "milk", StockState.Have, null, Today.AddDays(-2))]
            ),
            new PantryLocation(
                Guid.NewGuid(),
                "Freezer",
                [new(Guid.NewGuid(), "milk", StockState.Have, null, Today.AddDays(2))]
            ),
        ]);

        await Assert
            .That(PantryRules.FindDueSoonFoods(pantry, Today)["milk"])
            .IsEqualTo(Today.AddDays(2));
    }

    [Test]
    public async Task A_food_with_only_past_dates_or_none_is_not_due_soon()
    {
        var pantry = CreatePantry(("milk", StockState.Have, -1), ("yogurt", StockState.Have, null));

        await Assert.That(PantryRules.FindDueSoonFoods(pantry, Today)).IsEmpty();
    }

    [Test]
    public async Task The_window_is_counted_in_days_so_the_last_day_of_the_calendar_is_no_trouble()
    {
        var last = DateOnly.MaxValue;
        var pantry = new HouseholdPantry([
            new PantryLocation(
                Guid.NewGuid(),
                "Fridge",
                [new(Guid.NewGuid(), "milk", StockState.Have, null, last)]
            ),
        ]);

        await Assert.That(PantryRules.FindDueSoonFoods(pantry, last)["milk"]).IsEqualTo(last);
    }

    [Test]
    public async Task A_recipe_lists_the_foods_of_its_lines_that_are_due_soon_once_each_soonest_first_then_by_name()
    {
        var pantry = CreatePantry(
            ("yogurt", StockState.Have, 4),
            ("spinach", StockState.Have, 2),
            ("milk", StockState.Have, 2),
            ("lemon", StockState.Have, 30)
        );

        var fit = ComputeFit(
            pantry,
            "1 cup yogurt",
            "2 cups spinach",
            "1 cup milk",
            "1 cup yogurt",
            "1 lemon"
        );

        await Assert
            .That(fit.UseSoon)
            .IsEquivalentTo(
                [
                    new FoodDueSoon("Milk", Today.AddDays(2)),
                    new FoodDueSoon("Spinach", Today.AddDays(2)),
                    new FoodDueSoon("Yogurt", Today.AddDays(4)),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_staple_with_a_date_counts()
    {
        var pantry = CreatePantry(("salt", StockState.Have, 3));

        await Assert
            .That(ComputeFit(pantry, "1 tsp salt").UseSoon)
            .IsEquivalentTo(
                [new FoodDueSoon("Salt", Today.AddDays(3))],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task The_food_a_substitute_would_use_is_not_counted()
    {
        var table = new Substitutes([
            new Substitute("buttermilk", ["milk", "lemon"], "Use milk with lemon juice."),
        ]);
        var pantry = CreatePantry(("milk", StockState.Have, 2), ("lemon", StockState.Have, 2));

        var fit = RecipePantryFit.AssessRecipe(
            [new RecipeLineText(Recipe, Guid.NewGuid(), "1 cup buttermilk", null)],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            table,
            SimilarFoods.None,
            PantryRules.FindDueSoonFoods(pantry, Today)
        );

        await Assert.That(fit.Substituted).IsNotEmpty();
        await Assert.That(fit.UseSoon).IsEmpty();
    }

    [Test]
    public async Task A_recipe_with_no_food_due_soon_lists_none_and_each_recipe_in_the_list_has_its_own()
    {
        var other = Guid.NewGuid();
        var pantry = CreatePantry(("yogurt", StockState.Have, 1), ("milk", StockState.Have, 40));

        var fits = PantryRecipeFits.AssessRecipes(
            [
                new RecipeLineText(Recipe, Guid.NewGuid(), "1 cup yogurt", null),
                new RecipeLineText(other, Guid.NewGuid(), "1 cup milk", null),
            ],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            PantryRules.FindDueSoonFoods(pantry, Today)
        );

        await Assert
            .That(fits.Recipes.Single(r => r.RecipeId == Recipe).UseSoon)
            .IsEquivalentTo(
                [new FoodDueSoon("Yogurt", Today.AddDays(1))],
                CollectionOrdering.Matching
            );
        await Assert.That(fits.Recipes.Single(r => r.RecipeId == other).UseSoon).IsEmpty();
        await Assert.That(PantryRecipeFits.NotStocked.Recipes).IsEmpty();
        await Assert.That(RecipePantryFit.NotStocked.UseSoon).IsEmpty();
    }
}
