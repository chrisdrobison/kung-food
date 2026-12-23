using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class OwnItemsOfThePantry
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("milk", "Milk", ["whole milk"], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("spinach", "Spinach", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("green-pea", "Green pea", [], FoodCategory.Vegetable, FoodAisle.Produce),
    ]);

    private static readonly Guid Cupboard = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Fridge = Guid.Parse("00000000-0000-4000-8000-00000000000b");
    private static readonly Guid Stock = Guid.Parse("00000000-0000-4000-8000-0000000000c1");
    private static readonly Guid Recipe = Guid.NewGuid();

    private static HouseholdPantry TwoLocations =>
        new([new(Cupboard, "Cupboard", []), new(Fridge, "Fridge", [])]);

    private static HouseholdPantry AddOwn(
        HouseholdPantry pantry,
        Guid location,
        string name,
        StockState state = StockState.Have,
        Guid? id = null
    ) =>
        PantryRules
            .AddStock(pantry, location, id ?? Guid.NewGuid(), null, state, null, name)
            .Changed!;

    private static HouseholdPantry AddFood(HouseholdPantry pantry, Guid location, string food) =>
        PantryRules
            .AddStock(pantry, location, Guid.NewGuid(), food, StockState.Have, null)
            .Changed!;

    private static RecipeLineText CreateLine(string text) =>
        new(Recipe, Guid.NewGuid(), text, null);

    [Test]
    [Arguments("  Chili \t crisp ", "Chili crisp")]
    [Arguments("organic spinach", "organic spinach")]
    [Arguments("7", "7")]
    public async Task A_name_is_kept_as_typed_with_its_white_space_made_one(
        string typed,
        string kept
    )
    {
        var (item, problem) = PantryRules.ResolveItem(null, typed, Catalogue);

        await Assert.That(problem).IsNull();
        await Assert.That(item).IsEqualTo(new PantryItem(null, kept));
    }

    [Test]
    [Arguments(null)]
    [Arguments("   ")]
    [Arguments("!!!")]
    [Arguments("(frozen)")]
    [Arguments("a\0b")]
    public async Task A_name_with_no_word_or_none_at_all_is_refused(string? typed)
    {
        var (item, problem) = PantryRules.ResolveItem(null, typed, Catalogue);

        await Assert.That(problem).IsEqualTo(PantryProblem.ItemNameInvalid);
        await Assert.That(item).IsNull();
    }

    [Test]
    public async Task A_name_is_at_most_100_characters_once_cleaned()
    {
        var fits = PantryRules.ResolveItem(null, $" {new string('a', 100)} ", Catalogue);
        var over = PantryRules.ResolveItem(null, new string('a', 101), Catalogue);

        await Assert.That(fits.Problem).IsNull();
        await Assert.That(over.Problem).IsEqualTo(PantryProblem.ItemNameInvalid);
    }

    [Test]
    public async Task A_food_and_a_name_together_are_refused_and_an_unknown_food_is_unknown()
    {
        var both = PantryRules.ResolveItem("milk", "Milk", Catalogue);
        var unknown = PantryRules.ResolveItem("unobtainium", null, Catalogue);

        await Assert.That(both.Problem).IsEqualTo(PantryProblem.ItemNameInvalid);
        await Assert.That(unknown.Problem).IsEqualTo(PantryProblem.FoodUnknown);
    }

    [Test]
    [Arguments("Milk")]
    [Arguments(" WHOLE  milks ")]
    public async Task A_name_that_is_exactly_a_catalogue_name_is_that_food(string typed)
    {
        var (item, _) = PantryRules.ResolveItem(null, typed, Catalogue);

        await Assert.That(item).IsEqualTo(new PantryItem("milk", null));
    }

    [Test]
    public async Task An_own_item_is_in_a_location_once_whatever_the_case_or_plural()
    {
        var pantry = AddOwn(TwoLocations, Cupboard, "Chili crisp");

        var again = PantryRules.AddStock(
            pantry,
            Cupboard,
            Guid.NewGuid(),
            null,
            StockState.Have,
            null,
            "chili crisps"
        );
        var elsewhere = PantryRules.AddStock(
            pantry,
            Fridge,
            Guid.NewGuid(),
            null,
            StockState.Have,
            null,
            "chili crisps"
        );
        var another = PantryRules.AddStock(
            pantry,
            Cupboard,
            Guid.NewGuid(),
            null,
            StockState.Have,
            null,
            "Dog food"
        );

        await Assert.That(again.Problem).IsEqualTo(PantryProblem.FoodAlreadyStocked);
        await Assert.That(elsewhere.Changed).IsNotNull();
        await Assert.That(another.Changed).IsNotNull();
    }

    [Test]
    public async Task An_own_item_does_not_move_to_a_location_that_holds_it()
    {
        var pantry = AddOwn(TwoLocations, Cupboard, "Chili crisp", id: Stock);
        pantry = AddOwn(pantry, Fridge, "chili crisps");

        var moved = PantryRules.MoveStock(pantry, Stock, Fridge);

        await Assert.That(moved.Problem).IsEqualTo(PantryProblem.FoodAlreadyStocked);
    }

    [Test]
    public async Task Placing_an_own_item_turns_the_one_there_to_have_and_keeps_its_words()
    {
        var pantry = AddOwn(TwoLocations, Cupboard, "Chili crisp", StockState.Out);

        var placed = PantryRules.StockFoods(
            pantry,
            [
                new(Cupboard, null, Name: "chili crisps"),
                new(Cupboard, null, Name: "Chili Crisp"),
                new(Fridge, null, Name: "Dog food"),
            ],
            Guid.NewGuid
        );

        await Assert
            .That(
                placed.Changed!.Locations.SelectMany(l =>
                    l.Stock.Select(s => (l.Name, s.OwnName!, s.State))
                )
            )
            .IsEquivalentTo(
                [
                    ("Cupboard", "Chili crisp", StockState.Have),
                    ("Fridge", "Dog food", StockState.Have),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task The_pantry_reads_an_own_item_under_its_words_among_the_foods()
    {
        var pantry = AddFood(TwoLocations, Cupboard, "spinach");
        pantry = AddOwn(pantry, Cupboard, "Chili crisp");

        var view = PantryRules.BuildView(pantry, Catalogue);

        await Assert
            .That(view.Locations[0].Stock.Select(s => s.Name))
            .IsEquivalentTo(["Chili crisp", "Spinach"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Linking_turns_an_own_item_into_the_food_and_keeps_the_rest()
    {
        PantryRules.TryParseAmount(1, 2, "kg", out var amount);
        var day = new DateOnly(2027, 1, 2);
        var pantry = AddOwn(TwoLocations, Cupboard, "Frozen peas mix", StockState.Low, id: Stock);
        pantry = PantryRules.SetAmount(pantry, Stock, amount).Changed!;
        pantry = PantryRules.SetUseBy(pantry, Stock, day).Changed!;

        var linked = PantryRules.LinkStock(pantry, Stock, "green-pea");

        await Assert
            .That(linked.Changed!.Locations[0].Stock.Single())
            .IsEqualTo(new PantryStock(Stock, "green-pea", StockState.Low, amount, day));
    }

    [Test]
    public async Task Linking_is_refused_when_the_location_holds_the_food_or_the_stock_is_no_own_item()
    {
        var pantry = AddFood(TwoLocations, Cupboard, "green-pea");
        var food = pantry.Locations[0].Stock.Single().Id;
        pantry = AddOwn(pantry, Cupboard, "Frozen peas mix", id: Stock);

        var held = PantryRules.LinkStock(pantry, Stock, "green-pea");
        var notOwn = PantryRules.LinkStock(pantry, food, "milk");
        var none = PantryRules.LinkStock(pantry, Guid.NewGuid(), "milk");

        await Assert.That(held.Problem).IsEqualTo(PantryProblem.FoodAlreadyStocked);
        await Assert.That(notOwn.Problem).IsEqualTo(PantryProblem.NoSuchStock);
        await Assert.That(none.Problem).IsEqualTo(PantryProblem.NoSuchStock);
    }

    [Test]
    public async Task An_own_item_is_not_among_the_foods_on_hand_or_out()
    {
        var pantry = AddOwn(TwoLocations, Cupboard, "Chili crisp");
        pantry = AddOwn(pantry, Fridge, "Dog food", StockState.Out);

        await Assert.That(PantryRules.FindOnHandFoods(pantry)).IsEmpty();
        await Assert.That(PantryRules.FindOutOfStockFoods(pantry)).IsEmpty();
        await Assert.That(PantryRules.FindUseByDates(pantry, new(2027, 1, 1))).IsEmpty();
    }

    [Test]
    [Arguments(StockState.Have, LineFit.OnHand, 0)]
    [Arguments(StockState.Low, LineFit.OnHand, 0)]
    [Arguments(StockState.Out, LineFit.Unrecognised, 1)]
    public async Task A_line_the_catalogue_does_not_know_is_on_hand_by_an_own_item_of_its_words(
        StockState state,
        LineFit expected,
        int unrecognised
    )
    {
        var pantry = AddFood(TwoLocations, Cupboard, "milk");
        pantry = AddOwn(pantry, Cupboard, "Chili Crisp", state);

        var fit = RecipePantryFit.AssessRecipe(
            [CreateLine("2 tbsp chili crisps, to serve")],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            SimilarFoods.None,
            new Dictionary<string, DateOnly>(),
            PantryRules.FindOnHandOwnKeys(pantry)
        );

        await Assert.That(fit.Lines.Single().Fit).IsEqualTo(expected);
        await Assert.That(fit.Unrecognised).IsEqualTo(unrecognised);
    }

    [Test]
    public async Task An_own_item_never_stands_for_a_food_the_catalogue_knows()
    {
        var pantry = AddFood(TwoLocations, Cupboard, "milk");
        pantry = AddOwn(pantry, Cupboard, "organic spinach");

        var fit = RecipePantryFit.AssessRecipe(
            [CreateLine("organic spinach")],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            SimilarFoods.None,
            new Dictionary<string, DateOnly>(),
            PantryRules.FindOnHandOwnKeys(pantry)
        );

        await Assert.That(fit.Lines.Single().Fit).IsEqualTo(LineFit.ToBuy);
    }

    [Test]
    public async Task The_list_of_recipes_counts_no_line_an_own_item_covers()
    {
        var pantry = AddFood(TwoLocations, Cupboard, "milk");
        pantry = AddOwn(pantry, Cupboard, "Chili crisp");

        var fits = PantryRecipeFits.AssessRecipes(
            [CreateLine("2 tbsp chili crisp")],
            Catalogue,
            PantryRules.FindOnHandFoods(pantry),
            PantryRules.FindOutOfStockFoods(pantry),
            Substitutes.None,
            new Dictionary<string, DateOnly>(),
            PantryRules.FindOnHandOwnKeys(pantry)
        );

        await Assert.That(fits.Recipes.Single().Unrecognised).IsEqualTo(0);
    }

    [Test]
    public async Task The_planner_counts_no_line_an_own_item_covers()
    {
        var pantry = AddOwn(TwoLocations, Cupboard, "Chili crisp");

        var counts = RecipeFoods.CountUnrecognisedLines(
            [CreateLine("2 tbsp chili crisp"), CreateLine("1 tbsp gochujang")],
            Catalogue,
            PantryRules.FindOnHandOwnKeys(pantry)
        );

        await Assert.That(counts[Recipe]).IsEqualTo(1);
    }

    [Test]
    public async Task A_week_leaves_out_a_line_an_own_item_covers_and_names_the_item()
    {
        var pantry = AddFood(TwoLocations, Cupboard, "milk");
        pantry = AddOwn(pantry, Cupboard, "Chili crisp", StockState.Low);
        var line = new IngredientLine(Guid.NewGuid(), "2 tbsp chili crisp", null, null, null);
        var recipe = new Recipe(
            Recipe,
            "Noodles",
            [new IngredientGroup(Guid.NewGuid(), null, [line])],
            [],
            default,
            default,
            1
        );

        var left = WeekPantry.FindLeftOutLines(
            [recipe],
            new Dictionary<Guid, Recipe>(),
            Catalogue,
            pantry
        );

        await Assert.That(left.LineIds[Recipe]).IsEquivalentTo([line.Id]);
        await Assert.That(left.Foods).IsEquivalentTo([new LeftOutFood("Chili crisp", true)]);
    }

    [Test]
    public async Task Words_that_name_a_food_another_entry_places_there_are_that_entry()
    {
        var (placements, problem) = PantryRules.ResolvePlacements(
            [
                new(Cupboard, null, Name: "Spinach"),
                new(Cupboard, "spinach"),
                new(Cupboard, null, Name: "Milk"),
                new(Cupboard, null, Name: "whole milk"),
                new(Fridge, null, Name: "milk"),
            ],
            Catalogue
        );

        await Assert.That(problem).IsNull();
        await Assert
            .That(placements!.Select(p => (p.LocationId, p.FoodId!)))
            .IsEquivalentTo(
                [(Cupboard, "spinach"), (Cupboard, "milk"), (Fridge, "milk")],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_food_id_sent_twice_for_a_location_is_still_refused()
    {
        var (placements, _) = PantryRules.ResolvePlacements(
            [new(Cupboard, "milk"), new(Cupboard, "milk")],
            Catalogue
        );

        await Assert
            .That(PantryRules.StockFoods(TwoLocations, placements!, Guid.NewGuid).Problem)
            .IsEqualTo(PantryProblem.EntriesInvalid);
    }
}
