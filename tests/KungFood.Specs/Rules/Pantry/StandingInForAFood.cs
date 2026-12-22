using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class StandingInForAFood
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("buttermilk", "Buttermilk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("kefir", "Kefir", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("yogurt", "Yogurt", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("lemon", "Lemon", [], FoodCategory.Fruit, FoodAisle.Produce),
        new Food("vinegar", "Vinegar", [], FoodCategory.OilOrFat, FoodAisle.OilsAndVinegars),
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings),
        new Food("leek", "Leek", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("carrot", "Carrot", [], FoodCategory.Vegetable, FoodAisle.Produce),
    ]);

    private const string MilkAndLemon = "Use the same amount of milk with lemon juice.";
    private const string MilkAndVinegar = "Use the same amount of milk with vinegar.";
    private const string Kefir = "Use the same amount of kefir.";
    private const string Yogurt = "Thin yogurt with water.";

    private static readonly Substitutes Table = new([
        new Substitute("buttermilk", ["kefir"], Kefir),
        new Substitute("buttermilk", ["milk", "lemon"], MilkAndLemon),
        new Substitute("buttermilk", ["milk", "vinegar"], MilkAndVinegar),
        new Substitute("buttermilk", ["yogurt"], Yogurt),
        new Substitute("kefir", ["buttermilk"], "Use the same amount of buttermilk."),
    ]);

    private static readonly Guid Recipe = Guid.NewGuid();

    private static RecipeLineText CreateLine(string text) =>
        new(Recipe, Guid.NewGuid(), text, null);

    private static HouseholdPantry CreatePantry(params (string Food, StockState State)[] stock) =>
        new([
            new PantryLocation(
                Guid.NewGuid(),
                "Cupboard",
                [.. stock.Select(s => new PantryStock(Guid.NewGuid(), s.Food, s.State, null))]
            ),
        ]);

    private static RecipePantryFit ComputeFit(
        Substitutes table,
        HouseholdPantry pantry,
        params RecipeLineText[] lines
    ) =>
        RecipePantryFit.AssessRecipe(
            lines,
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            table,
            SimilarFoods.None,
            new Dictionary<string, DateOnly>()
        );

    private static RecipePantryFit ComputeFit(
        HouseholdPantry pantry,
        params RecipeLineText[] lines
    ) => ComputeFit(Table, pantry, lines);

    [Test]
    public async Task A_line_to_buy_with_what_stands_in_on_hand_is_a_substitute_and_not_missing()
    {
        var fit = ComputeFit(
            CreatePantry(("milk", StockState.Have), ("lemon", StockState.Low)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.Substitute);
        await Assert.That(fit.Lines[0].Substitute).IsEqualTo(MilkAndLemon);
        await Assert.That(fit.Missing).IsEmpty();
        await Assert
            .That(fit.Substituted)
            .IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_staple_the_pantry_does_not_list_completes_a_substitute_and_one_listed_as_out_does_not()
    {
        var unlisted = ComputeFit(
            CreatePantry(("milk", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );
        var listedOut = ComputeFit(
            CreatePantry(("milk", StockState.Have), ("vinegar", StockState.Out)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(unlisted.Lines[0].Fit).IsEqualTo(LineFit.Substitute);
        await Assert.That(unlisted.Lines[0].Substitute).IsEqualTo(MilkAndVinegar);
        await Assert.That(listedOut.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert.That(listedOut.Lines[0].Substitute).IsNull();
        await Assert
            .That(listedOut.Missing)
            .IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_substitute_of_foods_that_are_all_staples_is_not_used_for_it_needs_one_on_hand()
    {
        var table = new Substitutes([new Substitute("buttermilk", ["vinegar", "salt"], Kefir)]);

        var fit = ComputeFit(
            table,
            CreatePantry(("carrot", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
    }

    [Test]
    public async Task A_substitute_with_a_food_that_is_not_on_hand_and_not_a_staple_is_not_used()
    {
        var fit = ComputeFit(
            CreatePantry(("milk", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );
        var withLemon = ComputeFit(
            new Substitutes([new Substitute("buttermilk", ["milk", "lemon"], MilkAndLemon)]),
            CreatePantry(("milk", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Substitute).IsEqualTo(MilkAndVinegar);
        await Assert.That(withLemon.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
    }

    [Test]
    public async Task A_substitute_with_a_food_the_catalogue_does_not_know_is_not_used()
    {
        var table = new Substitutes([new Substitute("buttermilk", ["milk", "no-such"], Kefir)]);

        var fit = ComputeFit(
            table,
            CreatePantry(("milk", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
    }

    [Test]
    public async Task A_line_on_hand_stays_on_hand_whatever_else_is()
    {
        var fit = ComputeFit(
            CreatePantry(("buttermilk", StockState.Have), ("milk", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.OnHand);
        await Assert.That(fit.Lines[0].Substitute).IsNull();
        await Assert.That(fit.Substituted).IsEmpty();
    }

    [Test]
    public async Task The_first_usable_substitute_in_the_table_is_given()
    {
        var fit = ComputeFit(
            CreatePantry(
                ("milk", StockState.Have),
                ("lemon", StockState.Have),
                ("kefir", StockState.Have)
            ),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Substitute).IsEqualTo(Kefir);
    }

    [Test]
    public async Task A_substitute_with_a_food_an_eater_does_not_eat_is_skipped_for_the_next_or_none()
    {
        var pantry = CreatePantry(
            ("kefir", StockState.Have),
            ("milk", StockState.Have),
            ("lemon", StockState.Have)
        );

        var next = ComputeFit(
            Table.Without(new HashSet<string> { "kefir" }),
            pantry,
            CreateLine("1 cup buttermilk")
        );
        var none = ComputeFit(
            Table.Without(new HashSet<string> { "kefir", "milk" }),
            pantry,
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(next.Lines[0].Substitute).IsEqualTo(MilkAndLemon);
        await Assert.That(none.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert.That(none.Missing).IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Substitutes_do_not_chain()
    {
        var fit = ComputeFit(
            CreatePantry(("milk", StockState.Have), ("lemon", StockState.Have)),
            CreateLine("1 cup kefir")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
    }

    [Test]
    public async Task Substituted_and_missing_name_each_food_once_in_recipe_order()
    {
        var fit = ComputeFit(
            CreatePantry(("milk", StockState.Have), ("lemon", StockState.Have)),
            CreateLine("1 carrot"),
            CreateLine("1 cup buttermilk"),
            CreateLine("1 leek"),
            CreateLine("2 tbsp buttermilk"),
            CreateLine("1 leek"),
            CreateLine("2 tbsp gochujang")
        );

        await Assert
            .That(fit.Substituted)
            .IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
        await Assert
            .That(fit.Missing)
            .IsEquivalentTo(["Carrot", "Leek"], CollectionOrdering.Matching);
        await Assert.That(fit.Unrecognised).IsEqualTo(1);
    }

    [Test]
    public async Task Each_recipe_in_the_list_says_what_it_substitutes()
    {
        var pantry = CreatePantry(("milk", StockState.Have), ("lemon", StockState.Have));

        var fits = PantryRecipeFits.AssessRecipes(
            [CreateLine("1 cup buttermilk"), CreateLine("1 carrot")],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Table,
            new Dictionary<string, DateOnly>()
        );

        await Assert
            .That(fits.Recipes[0].Substituted)
            .IsEquivalentTo(["Buttermilk"], CollectionOrdering.Matching);
        await Assert
            .That(fits.Recipes[0].Missing)
            .IsEquivalentTo(["Carrot"], CollectionOrdering.Matching);
    }
}
