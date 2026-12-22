using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class FittingARecipeToThePantry
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("rice", "Rice", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
        new Food("leek", "Leek", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("carrot", "Carrot", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings),
        new Food("flour", "Flour", [], FoodCategory.BakingStaple, FoodAisle.BakingAndSweeteners),
    ]);

    private static readonly Guid Recipe = Guid.NewGuid();

    private static RecipeLineText Line(string text) => new(Recipe, Guid.NewGuid(), text, null);

    private static HouseholdPantry Pantry(params (string Food, StockState State)[] stock) =>
        new([
            new PantryLocation(
                Guid.NewGuid(),
                "Cupboard",
                [.. stock.Select(s => new PantryStock(Guid.NewGuid(), s.Food, s.State, null))]
            ),
        ]);

    private static RecipePantryFit FitOf(HouseholdPantry pantry, params RecipeLineText[] lines) =>
        RecipePantryFit.AssessRecipe(
            lines,
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            SimilarFoods.None,
            new Dictionary<string, DateOnly>()
        );

    private static LineFit[] FitsOf(RecipePantryFit fit) => [.. fit.Lines.Select(l => l.Fit)];

    [Test]
    public async Task A_line_is_on_hand_to_buy_a_staple_or_unrecognised()
    {
        var fit = FitOf(
            Pantry(("rice", StockState.Have)),
            Line("1 cup rice"),
            Line("1 leek"),
            Line("1 tsp salt"),
            Line("2 tbsp gochujang")
        );

        await Assert
            .That(FitsOf(fit))
            .IsEquivalentTo(
                [LineFit.OnHand, LineFit.ToBuy, LineFit.Staple, LineFit.Unrecognised],
                CollectionOrdering.Matching
            );
        await Assert.That(fit.Missing).IsEquivalentTo(["Leek"], CollectionOrdering.Matching);
        await Assert.That(fit.Unrecognised).IsEqualTo(1);
        await Assert.That(fit.Stocked).IsTrue();
    }

    [Test]
    public async Task A_food_that_is_low_is_on_hand()
    {
        var fit = FitOf(
            Pantry(("rice", StockState.Have), ("leek", StockState.Low)),
            Line("1 leek")
        );

        await Assert
            .That(FitsOf(fit))
            .IsEquivalentTo([LineFit.OnHand], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_food_that_is_out_in_one_location_and_have_in_another_is_on_hand()
    {
        var pantry = new HouseholdPantry([
            new PantryLocation(
                Guid.NewGuid(),
                "Fridge",
                [new PantryStock(Guid.NewGuid(), "leek", StockState.Out, null)]
            ),
            new PantryLocation(
                Guid.NewGuid(),
                "Freezer",
                [new PantryStock(Guid.NewGuid(), "leek", StockState.Have, null)]
            ),
        ]);

        var fit = FitOf(pantry, Line("1 leek"));

        await Assert
            .That(FitsOf(fit))
            .IsEquivalentTo([LineFit.OnHand], CollectionOrdering.Matching);
        await Assert.That(PantryRules.FindOutOfStockFoods(pantry)).IsEmpty();
    }

    [Test]
    public async Task A_food_that_is_out_everywhere_is_to_buy()
    {
        var fit = FitOf(
            Pantry(("rice", StockState.Have), ("leek", StockState.Out)),
            Line("1 leek")
        );

        await Assert.That(FitsOf(fit)).IsEquivalentTo([LineFit.ToBuy], CollectionOrdering.Matching);
        await Assert.That(fit.Missing).IsEquivalentTo(["Leek"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_staple_the_pantry_lists_as_out_is_to_buy_and_one_it_does_not_list_is_not()
    {
        var fit = FitOf(
            Pantry(("rice", StockState.Have), ("salt", StockState.Out)),
            Line("1 tsp salt"),
            Line("1 cup flour")
        );

        await Assert
            .That(FitsOf(fit))
            .IsEquivalentTo([LineFit.ToBuy, LineFit.Staple], CollectionOrdering.Matching);
        await Assert.That(fit.Missing).IsEquivalentTo(["Salt"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_food_on_two_lines_is_one_missing_food_and_both_lines_are_to_buy()
    {
        var fit = FitOf(
            Pantry(("rice", StockState.Have)),
            Line("1 leek"),
            Line("1 carrot"),
            Line("2 leeks, sliced")
        );

        await Assert
            .That(FitsOf(fit))
            .IsEquivalentTo(
                [LineFit.ToBuy, LineFit.ToBuy, LineFit.ToBuy],
                CollectionOrdering.Matching
            );
        await Assert
            .That(fit.Missing)
            .IsEquivalentTo(["Leek", "Carrot"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_line_with_no_text_is_left_out()
    {
        var fit = FitOf(Pantry(("rice", StockState.Have)), Line("1 leek"), Line("  "));

        await Assert.That(fit.Lines.Count).IsEqualTo(1);
    }

    [Test]
    public async Task The_recipes_listed_are_those_with_lines_that_have_text()
    {
        var other = Guid.NewGuid();
        var pantry = Pantry(("rice", StockState.Have));

        var fits = PantryRecipeFits.AssessRecipes(
            [Line("1 leek"), new RecipeLineText(other, Guid.NewGuid(), " ", null)],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            new Dictionary<string, DateOnly>()
        );

        await Assert
            .That(fits.Recipes.Select(r => r.RecipeId))
            .IsEquivalentTo([Recipe], CollectionOrdering.Matching);
        await Assert
            .That(fits.Recipes[0].Missing)
            .IsEquivalentTo(["Leek"], CollectionOrdering.Matching);
    }
}
