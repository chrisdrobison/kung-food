using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class LeavingOutThePantryFromAWeek
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("rice", "Rice", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
        new Food("leek", "Leek", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food("egg", "Egg", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("buttermilk", "Buttermilk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("kefir", "Kefir", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings),
    ]);

    private static readonly Guid Risotto = Guid.NewGuid();
    private static readonly Guid Omelette = Guid.NewGuid();

    private static RecipeLineText CreateLine(Guid recipe, string text) =>
        new(recipe, Guid.NewGuid(), text, null);

    private static WeekLeftOut ComputeLeftOut(
        HouseholdPantry pantry,
        params RecipeLineText[] lines
    ) =>
        WeekPantry.FindLeftOutLines(
            lines
                .GroupBy(l => l.RecipeId)
                .Select(g =>
                    CreateRecipe(g.Key, [.. g.Select(l => CreateIngredientLine(l.LineId, l.Text))])
                ),
            new Dictionary<Guid, Recipe>(),
            Catalogue,
            pantry
        );

    private static IngredientLine CreateIngredientLine(Guid id, string text) =>
        new(id, text, null, null, null);

    private static Recipe CreateRecipe(Guid id, params IngredientLine[] lines) =>
        new(
            id,
            "Dish",
            [new IngredientGroup(Guid.NewGuid(), null, lines)],
            [],
            default,
            default,
            1
        );

    private static IngredientLine CreateLinkingLine(string food, Recipe linked, bool hasFactor) =>
        CreateIngredientLine(Guid.NewGuid(), food) with
        {
            Food = food,
            Quantity = hasFactor ? Quantity.Exact(Rational.One, null) : null,
            SubRecipeId = linked.Id,
            SubRecipeTitle = linked.Title,
            SubRecipeYield = new RecipeYield(Rational.One, null, food),
        };

    private static IReadOnlySet<Guid> GetLeftOutLineIds(WeekLeftOut left, Guid recipe) =>
        left.LineIds.GetValueOrDefault(recipe) ?? new HashSet<Guid>();

    [Test]
    public async Task A_food_on_hand_is_left_out_and_named_and_the_rest_is_bought()
    {
        var rice = CreateLine(Risotto, "1 cup rice");
        var leek = CreateLine(Risotto, "2 leeks");

        var left = ComputeLeftOut(CreatePantry(("rice", StockState.Have)), rice, leek);

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEquivalentTo([rice.LineId]);
        await Assert.That(left.Foods).IsEquivalentTo([new LeftOutFood("Rice", false)]);
    }

    [Test]
    public async Task A_food_that_is_low_in_every_location_is_left_out_and_flagged_low()
    {
        var rice = CreateLine(Risotto, "1 cup rice");

        var left = ComputeLeftOut(
            CreatePantry(("rice", StockState.Low), ("egg", StockState.Have)),
            rice
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEquivalentTo([rice.LineId]);
        await Assert.That(left.Foods).IsEquivalentTo([new LeftOutFood("Rice", true)]);
    }

    [Test]
    public async Task A_food_that_is_low_in_one_location_and_have_in_another_is_not_flagged_low()
    {
        var pantry = new HouseholdPantry([
            new PantryLocation(
                Guid.NewGuid(),
                "Cupboard",
                [new PantryStock(Guid.NewGuid(), "rice", StockState.Low, null)]
            ),
            new PantryLocation(
                Guid.NewGuid(),
                "Shelf",
                [new PantryStock(Guid.NewGuid(), "rice", StockState.Have, null)]
            ),
        ]);

        var left = ComputeLeftOut(pantry, CreateLine(Risotto, "1 cup rice"));

        await Assert.That(left.Foods).IsEquivalentTo([new LeftOutFood("Rice", false)]);
    }

    [Test]
    public async Task A_food_that_is_out_everywhere_is_bought()
    {
        var left = ComputeLeftOut(
            CreatePantry(("rice", StockState.Out), ("egg", StockState.Have)),
            CreateLine(Risotto, "1 cup rice")
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEmpty();
        await Assert.That(left.Foods).IsEmpty();
    }

    [Test]
    public async Task A_staple_is_left_out_without_being_named_unless_the_pantry_says_it_is_out()
    {
        var salt = CreateLine(Risotto, "1 tsp salt");

        var kept = ComputeLeftOut(CreatePantry(("rice", StockState.Have)), salt);
        var out_ = ComputeLeftOut(
            CreatePantry(("rice", StockState.Have), ("salt", StockState.Out)),
            salt
        );

        await Assert.That(GetLeftOutLineIds(kept, Risotto)).IsEquivalentTo([salt.LineId]);
        await Assert.That(kept.Foods).IsEmpty();
        await Assert.That(GetLeftOutLineIds(out_, Risotto)).IsEmpty();
    }

    [Test]
    public async Task A_line_only_a_substitute_covers_is_bought()
    {
        var left = ComputeLeftOut(
            CreatePantry(("kefir", StockState.Have)),
            CreateLine(Risotto, "1 cup buttermilk")
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEmpty();
        await Assert.That(left.Foods).IsEmpty();
    }

    [Test]
    public async Task A_food_two_recipes_share_is_left_out_of_both_and_named_once_in_the_order_the_week_uses_foods()
    {
        var egg = CreateLine(Omelette, "3 eggs");
        var rice1 = CreateLine(Risotto, "1 cup rice");
        var rice2 = CreateLine(Omelette, "1 cup rice");
        var pantry = CreatePantry(("rice", StockState.Have), ("egg", StockState.Have));

        var left = ComputeLeftOut(pantry, rice1, egg, rice2);

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEquivalentTo([rice1.LineId]);
        await Assert
            .That(GetLeftOutLineIds(left, Omelette))
            .IsEquivalentTo([egg.LineId, rice2.LineId]);
        await Assert
            .That(left.Foods)
            .IsEquivalentTo(
                [new LeftOutFood("Rice", false), new LeftOutFood("Egg", false)],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_know_is_bought()
    {
        var left = ComputeLeftOut(
            CreatePantry(("rice", StockState.Have)),
            CreateLine(Risotto, "2 tbsp gochujang")
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEmpty();
        await Assert.That(left.Foods).IsEmpty();
    }

    [Test]
    public async Task With_nothing_on_hand_nothing_is_left_out_staples_included()
    {
        var left = ComputeLeftOut(
            CreatePantry(("rice", StockState.Out)),
            CreateLine(Risotto, "1 cup rice"),
            CreateLine(Risotto, "1 tsp salt")
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEmpty();
        await Assert.That(left.Foods).IsEmpty();
    }

    [Test]
    public async Task A_linked_recipes_lines_are_judged_and_recorded_under_the_outer_recipe()
    {
        var rice = CreateIngredientLine(Guid.NewGuid(), "1 cup rice");
        var leek = CreateIngredientLine(Guid.NewGuid(), "2 leeks");
        var filling = CreateRecipe(Guid.NewGuid(), rice, leek);
        var link = CreateLinkingLine("filling", filling, hasFactor: true);

        var left = WeekPantry.FindLeftOutLines(
            [CreateRecipe(Risotto, link)],
            new Dictionary<Guid, Recipe> { [filling.Id] = filling },
            Catalogue,
            CreatePantry(("rice", StockState.Have))
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEquivalentTo([rice.Id]);
        await Assert.That(left.LineIds.Keys).IsEquivalentTo([Risotto]);
        await Assert.That(left.Foods).IsEquivalentTo([new LeftOutFood("Rice", false)]);
    }

    [Test]
    public async Task A_linking_line_whose_own_food_is_on_hand_is_left_out_and_its_recipe_is_not_looked_at()
    {
        var filling = CreateRecipe(
            Guid.NewGuid(),
            CreateIngredientLine(Guid.NewGuid(), "1 cup rice")
        );
        var link = CreateLinkingLine("egg", filling, hasFactor: true);

        var left = WeekPantry.FindLeftOutLines(
            [CreateRecipe(Risotto, link)],
            new Dictionary<Guid, Recipe> { [filling.Id] = filling },
            Catalogue,
            CreatePantry(("rice", StockState.Have), ("egg", StockState.Have))
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEquivalentTo([link.Id]);
        await Assert.That(left.Foods).IsEquivalentTo([new LeftOutFood("Egg", false)]);
    }

    [Test]
    public async Task A_link_with_no_factor_is_judged_as_itself_only()
    {
        var filling = CreateRecipe(
            Guid.NewGuid(),
            CreateIngredientLine(Guid.NewGuid(), "1 cup rice")
        );
        var link = CreateLinkingLine("filling", filling, hasFactor: false);

        var left = WeekPantry.FindLeftOutLines(
            [CreateRecipe(Risotto, link)],
            new Dictionary<Guid, Recipe> { [filling.Id] = filling },
            Catalogue,
            CreatePantry(("rice", StockState.Have))
        );

        await Assert.That(GetLeftOutLineIds(left, Risotto)).IsEmpty();
        await Assert.That(left.Foods).IsEmpty();
    }
}
