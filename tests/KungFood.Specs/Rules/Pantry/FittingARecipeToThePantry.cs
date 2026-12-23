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

    private static RecipeLineText CreateLine(string text) =>
        new(Recipe, Guid.NewGuid(), text, null);

    private static RecipePantryFit ComputeFit(
        HouseholdPantry pantry,
        params RecipeLineText[] lines
    ) =>
        RecipePantryFit.AssessRecipe(
            lines,
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            SimilarFoods.None,
            new Dictionary<string, DateOnly>(),
            low: PantryRules.FindLowFoods(pantry)
        );

    private static LineFit[] GetLineFits(RecipePantryFit fit) => [.. fit.Lines.Select(l => l.Fit)];

    [Test]
    public async Task A_line_is_on_hand_to_buy_a_staple_or_unrecognised()
    {
        var fit = ComputeFit(
            CreatePantry(("rice", StockState.Have)),
            CreateLine("1 cup rice"),
            CreateLine("1 leek"),
            CreateLine("1 tsp salt"),
            CreateLine("2 tbsp gochujang")
        );

        await Assert
            .That(GetLineFits(fit))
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
        var fit = ComputeFit(
            CreatePantry(("rice", StockState.Have), ("leek", StockState.Low)),
            CreateLine("1 leek")
        );

        await Assert
            .That(GetLineFits(fit))
            .IsEquivalentTo([LineFit.OnHand], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_food_is_low_only_when_every_stock_of_it_on_hand_is_low()
    {
        var pantry = new HouseholdPantry([
            new PantryLocation(
                Guid.NewGuid(),
                "Fridge",
                [
                    new PantryStock(Guid.NewGuid(), "leek", StockState.Low, null),
                    new PantryStock(Guid.NewGuid(), "carrot", StockState.Low, null),
                    new PantryStock(Guid.NewGuid(), "rice", StockState.Out, null),
                ]
            ),
            new PantryLocation(
                Guid.NewGuid(),
                "Freezer",
                [
                    new PantryStock(Guid.NewGuid(), "leek", StockState.Out, null),
                    new PantryStock(Guid.NewGuid(), "carrot", StockState.Have, null),
                ]
            ),
        ]);

        var fit = ComputeFit(
            pantry,
            CreateLine("1 leek"),
            CreateLine("1 carrot"),
            CreateLine("1 cup rice")
        );

        await Assert
            .That(fit.Lines.Select(l => (l.Fit, l.Low)))
            .IsEquivalentTo(
                [(LineFit.OnHand, true), (LineFit.OnHand, false), (LineFit.ToBuy, false)],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_line_an_own_item_covers_is_not_low()
    {
        var pantry = new HouseholdPantry([
            new PantryLocation(
                Guid.NewGuid(),
                "Cupboard",
                [new PantryStock(Guid.NewGuid(), null, StockState.Low, null, OwnName: "gochujang")]
            ),
        ]);

        var fit = RecipePantryFit.AssessRecipe(
            [CreateLine("gochujang")],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            SimilarFoods.None,
            new Dictionary<string, DateOnly>(),
            PantryRules.FindOnHandOwnKeys(pantry),
            PantryRules.FindLowFoods(pantry)
        );

        await Assert
            .That(fit.Lines.Select(l => (l.Fit, l.Low)))
            .IsEquivalentTo([(LineFit.OnHand, false)], CollectionOrdering.Matching);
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

        var fit = ComputeFit(pantry, CreateLine("1 leek"));

        await Assert
            .That(GetLineFits(fit))
            .IsEquivalentTo([LineFit.OnHand], CollectionOrdering.Matching);
        await Assert.That(PantryRules.FindOutOfStockFoods(pantry)).IsEmpty();
    }

    [Test]
    public async Task A_food_that_is_out_everywhere_is_to_buy()
    {
        var fit = ComputeFit(
            CreatePantry(("rice", StockState.Have), ("leek", StockState.Out)),
            CreateLine("1 leek")
        );

        await Assert
            .That(GetLineFits(fit))
            .IsEquivalentTo([LineFit.ToBuy], CollectionOrdering.Matching);
        await Assert.That(fit.Missing).IsEquivalentTo(["Leek"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_staple_the_pantry_lists_as_out_is_to_buy_and_one_it_does_not_list_is_not()
    {
        var fit = ComputeFit(
            CreatePantry(("rice", StockState.Have), ("salt", StockState.Out)),
            CreateLine("1 tsp salt"),
            CreateLine("1 cup flour")
        );

        await Assert
            .That(GetLineFits(fit))
            .IsEquivalentTo([LineFit.ToBuy, LineFit.Staple], CollectionOrdering.Matching);
        await Assert.That(fit.Missing).IsEquivalentTo(["Salt"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_food_on_two_lines_is_one_missing_food_and_both_lines_are_to_buy()
    {
        var fit = ComputeFit(
            CreatePantry(("rice", StockState.Have)),
            CreateLine("1 leek"),
            CreateLine("1 carrot"),
            CreateLine("2 leeks, sliced")
        );

        await Assert
            .That(GetLineFits(fit))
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
        var fit = ComputeFit(
            CreatePantry(("rice", StockState.Have)),
            CreateLine("1 leek"),
            CreateLine("  ")
        );

        await Assert.That(fit.Lines.Count).IsEqualTo(1);
    }

    [Test]
    public async Task The_recipes_listed_are_those_with_lines_that_have_text()
    {
        var other = Guid.NewGuid();
        var pantry = CreatePantry(("rice", StockState.Have));

        var fits = PantryRecipeFits.AssessRecipes(
            [CreateLine("1 leek"), new RecipeLineText(other, Guid.NewGuid(), " ", null)],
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
