using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class RecipesThatUseAnItem
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("leek", "Leek", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("carrot", "Carrot", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("rice", "Rice", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("chili-oil", "Chili oil", [], FoodCategory.OilOrFat, FoodAisle.OilsAndVinegars),
    ]);

    [Test]
    public async Task Only_the_recipes_with_the_food_are_listed_the_fewest_to_buy_first()
    {
        var stock = CreateStock("leek");
        var far = CreateRecipe("Apple pie", "2 leeks", "1 carrot", "1 cup rice");
        var near = CreateRecipe("Zucchini soup", "1 leek", "1 carrot");
        var without = CreateRecipe("Rice", "1 cup rice");

        var chosen = Choose(stock, [far, near, without]);

        await AssertTitles(chosen, "Zucchini soup", "Apple pie");
        await Assert.That(chosen[0].Shortfall.Missing).IsEquivalentTo(["Carrot"]);
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_know_counts_as_one_to_buy()
    {
        var stock = CreateStock("leek");
        var unknown = CreateRecipe("Alpha", "1 leek", "1 zorblax", "1 quibble");
        var one = CreateRecipe("Beta", "1 leek", "1 carrot");

        await AssertTitles(Choose(stock, [unknown, one]), "Beta", "Alpha");
    }

    [Test]
    public async Task Recipes_needing_as_much_go_by_substitutes_then_title_then_id()
    {
        var stock = CreateStock("leek");
        var substituted = CreateRecipe("Apple", "1 leek", "1 cup milk");
        var later = CreateRecipe("cherry", "1 leek", "1 carrot");
        var sooner = CreateRecipe("Banana", "1 leek", "1 carrot");
        var twin = CreateRecipe("Banana", "1 leek", "1 carrot") with
        {
            Id = new Guid("ffffffff-ffff-ffff-ffff-ffffffffffff"),
        };

        var chosen = Choose(
            stock,
            [substituted, later, twin, sooner],
            new Substitutes([new Substitute("milk", ["rice"], "Use rice.")]),
            ("rice", StockState.Have)
        );

        // Apple needs nothing from the store but a substitute; the others each need a carrot.
        await Assert
            .That(chosen.Select(c => c.Listing.Id))
            .IsEquivalentTo(
                [substituted.Id, sooner.Id, twin.Id, later.Id],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task No_more_than_twenty_recipes_are_listed()
    {
        var recipes = Enumerable
            .Range(10, 23)
            .Select(n => CreateRecipe($"Soup {n}", "1 leek"))
            .ToArray();

        var chosen = Choose(CreateStock("leek"), recipes);

        await Assert.That(chosen.Count).IsEqualTo(20);
        await Assert.That(chosen[^1].Listing.Title).IsEqualTo("Soup 29");
    }

    [Test]
    public async Task An_item_that_is_out_still_has_its_recipes()
    {
        var stock = CreateStock("leek", state: StockState.Out);

        var chosen = Choose(stock, [CreateRecipe("Soup", "1 leek")]);

        await AssertTitles(chosen, "Soup");
        await Assert.That(chosen[0].Shortfall.Missing).IsEquivalentTo(["Leek"]);
    }

    [Test]
    public async Task An_own_item_is_used_by_unknown_lines_with_its_words_and_not_by_a_food_of_like_words()
    {
        var stock = CreateStock(null, "chili crisp");
        var own = CreateRecipe("Noodles", "2 tbsp chili crisp");
        var like = CreateRecipe("Eggs", "1 tbsp chili oil");

        await AssertTitles(Choose(stock, [own, like]), "Noodles");
    }

    private static async Task AssertTitles(
        IReadOnlyList<PantryStockRecipe> chosen,
        params string[] titles
    ) =>
        await Assert
            .That(chosen.Select(c => c.Listing.Title))
            .IsEquivalentTo(titles, CollectionOrdering.Matching);

    private static PantryStock CreateStock(
        string? foodId,
        string? ownName = null,
        StockState state = StockState.Have
    ) => new(Guid.NewGuid(), foodId, state, null, OwnName: ownName);

    private sealed record Written(Guid Id, string Title, string[] Lines);

    private static Written CreateRecipe(string title, params string[] lines) =>
        new(Guid.NewGuid(), title, lines);

    private static IReadOnlyList<PantryStockRecipe> Choose(
        PantryStock stock,
        Written[] recipes,
        Substitutes? substitutes = null,
        params (string Food, StockState State)[] held
    ) =>
        PantryStockRecipes.ChooseRecipes(
            stock,
            new HouseholdPantry([
                new PantryLocation(
                    Guid.NewGuid(),
                    "Shelf",
                    [stock, .. held.Select(h => CreateStock(h.Food, state: h.State))]
                ),
            ]),
            [
                .. recipes.SelectMany(r =>
                    r.Lines.Select(l => new RecipeLineText(r.Id, Guid.NewGuid(), l, null))
                ),
            ],
            [.. recipes.Select(r => new RecipeListing(r.Id, r.Title, DateTimeOffset.UnixEpoch))],
            Catalogue,
            substitutes ?? Substitutes.None
        );
}
