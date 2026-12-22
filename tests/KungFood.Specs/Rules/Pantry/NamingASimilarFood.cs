using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class NamingASimilarFood
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("salmon", "Salmon", [], FoodCategory.Seafood, FoodAisle.MeatAndSeafood),
        new Food("trout", "Trout", [], FoodCategory.Seafood, FoodAisle.MeatAndSeafood),
        new Food("mackerel", "Mackerel", [], FoodCategory.Seafood, FoodAisle.MeatAndSeafood),
        new Food("sardine", "Sardine", [], FoodCategory.Seafood, FoodAisle.MeatAndSeafood),
        new Food("buttermilk", "Buttermilk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("kefir", "Kefir", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("yogurt", "Yogurt", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("lemon", "Lemon", [], FoodCategory.Fruit, FoodAisle.Produce),
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings),
        new Food("carrot", "Carrot", [], FoodCategory.Vegetable, FoodAisle.Produce),
    ]);

    private static readonly SimilarFoods Groups = new([
        ["salmon", "trout", "mackerel", "sardine"],
        ["buttermilk", "kefir"],
        ["kefir", "yogurt"],
        ["salmon", "salt"],
    ]);

    private static readonly Guid Recipe = Guid.NewGuid();

    private static RecipeLineText CreateLine(string text) =>
        new(Recipe, Guid.NewGuid(), text, null);

    private static HouseholdPantry CreatePantry(params (string Food, StockState State)[] stock) =>
        new([
            new PantryLocation(
                Guid.NewGuid(),
                "Fridge",
                [.. stock.Select(s => new PantryStock(Guid.NewGuid(), s.Food, s.State, null))]
            ),
        ]);

    private static RecipePantryFit ComputeFit(
        SimilarFoods similar,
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
            similar,
            new Dictionary<string, DateOnly>()
        );

    private static RecipePantryFit ComputeFit(
        HouseholdPantry pantry,
        params RecipeLineText[] lines
    ) => ComputeFit(Groups, Substitutes.None, pantry, lines);

    [Test]
    public async Task A_line_to_buy_names_a_similar_food_on_hand_and_stays_to_buy_and_missing()
    {
        var fit = ComputeFit(CreatePantry(("trout", StockState.Have)), CreateLine("1 lb salmon"));

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert
            .That(fit.Lines[0].Similar)
            .IsEquivalentTo(["Trout"], CollectionOrdering.Matching);
        await Assert.That(fit.Missing).IsEquivalentTo(["Salmon"], CollectionOrdering.Matching);
        await Assert.That(fit.Substituted).IsEmpty();
    }

    [Test]
    public async Task A_food_that_is_low_counts_as_on_hand()
    {
        var fit = ComputeFit(CreatePantry(("trout", StockState.Low)), CreateLine("1 lb salmon"));

        await Assert
            .That(fit.Lines[0].Similar)
            .IsEquivalentTo(["Trout"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_line_with_a_usable_substitute_names_no_similar_food()
    {
        var table = new Substitutes([new Substitute("buttermilk", ["milk"], "Use milk.")]);

        var fit = ComputeFit(
            Groups,
            table,
            CreatePantry(("milk", StockState.Have), ("kefir", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.Substitute);
        await Assert.That(fit.Lines[0].Similar).IsEmpty();
    }

    [Test]
    public async Task A_food_with_rows_that_cannot_be_used_now_still_names_a_similar_food()
    {
        var table = new Substitutes([new Substitute("buttermilk", ["milk", "lemon"], "Use milk.")]);

        var fit = ComputeFit(
            Groups,
            table,
            CreatePantry(("milk", StockState.Have), ("kefir", StockState.Have)),
            CreateLine("1 cup buttermilk")
        );

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert
            .That(fit.Lines[0].Similar)
            .IsEquivalentTo(["Kefir"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_similar_food_that_is_out_or_a_staple_the_pantry_does_not_list_is_not_named()
    {
        var isOut = ComputeFit(CreatePantry(("trout", StockState.Out)), CreateLine("1 lb salmon"));
        var unlisted = ComputeFit(
            CreatePantry(("carrot", StockState.Have)),
            CreateLine("1 lb salmon")
        );

        await Assert.That(isOut.Lines[0].Similar).IsEmpty();
        await Assert.That(unlisted.Lines[0].Similar).IsEmpty();
    }

    [Test]
    public async Task A_line_on_hand_or_a_food_in_no_group_names_no_similar_food()
    {
        var pantry = CreatePantry(
            ("salmon", StockState.Have),
            ("trout", StockState.Have),
            ("milk", StockState.Have)
        );

        var fit = ComputeFit(pantry, CreateLine("1 lb salmon"), CreateLine("1 carrot"));

        await Assert.That(fit.Lines[0].Fit).IsEqualTo(LineFit.OnHand);
        await Assert.That(fit.Lines[0].Similar).IsEmpty();
        await Assert.That(fit.Lines[1].Fit).IsEqualTo(LineFit.ToBuy);
        await Assert.That(fit.Lines[1].Similar).IsEmpty();
    }

    [Test]
    public async Task A_food_an_eater_does_not_eat_is_left_out_and_the_next_on_hand_is_named()
    {
        var pantry = CreatePantry(("trout", StockState.Have), ("mackerel", StockState.Have));

        var next = ComputeFit(
            Groups.Without(new HashSet<string> { "trout" }),
            Substitutes.None,
            pantry,
            CreateLine("1 lb salmon")
        );
        var none = ComputeFit(
            Groups.Without(new HashSet<string> { "trout", "mackerel" }),
            Substitutes.None,
            pantry,
            CreateLine("1 lb salmon")
        );

        await Assert
            .That(next.Lines[0].Similar)
            .IsEquivalentTo(["Mackerel"], CollectionOrdering.Matching);
        await Assert.That(none.Lines[0].Similar).IsEmpty();
    }

    [Test]
    public async Task At_most_two_are_named_in_the_order_of_the_groups()
    {
        var fit = ComputeFit(
            CreatePantry(
                ("sardine", StockState.Have),
                ("mackerel", StockState.Have),
                ("trout", StockState.Have)
            ),
            CreateLine("1 lb salmon")
        );

        await Assert
            .That(fit.Lines[0].Similar)
            .IsEquivalentTo(["Trout", "Mackerel"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_food_in_several_groups_is_named_once_group_by_group()
    {
        var groups = new SimilarFoods([
            ["kefir", "milk"],
            ["kefir", "yogurt", "milk"],
        ]);

        await Assert
            .That(groups.FindSimilar("kefir"))
            .IsEquivalentTo(["milk", "yogurt"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_line_with_a_similar_food_is_still_missing_in_the_recipe_list()
    {
        var pantry = CreatePantry(("trout", StockState.Have));

        var fits = PantryRecipeFits.AssessRecipes(
            [CreateLine("1 lb salmon")],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            new Dictionary<string, DateOnly>()
        );

        await Assert
            .That(fits.Recipes[0].Missing)
            .IsEquivalentTo(["Salmon"], CollectionOrdering.Matching);
    }
}
