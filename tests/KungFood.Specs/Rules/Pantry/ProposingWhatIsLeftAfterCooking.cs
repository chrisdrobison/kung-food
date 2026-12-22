using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Pantry;

public class ProposingWhatIsLeftAfterCooking
{
    private static readonly Guid Fridge = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Cupboard = Guid.Parse("00000000-0000-4000-8000-00000000000b");

    private static readonly FoodCatalogue Catalogue = new([
        new Food("egg", "Egg", [], FoodCategory.Egg, FoodAisle.DairyAndEggs) { Unsized = "large" },
        new Food("flour", "Flour", [], FoodCategory.BakingStaple, FoodAisle.BakingAndSweeteners)
        {
            Portions = [new("cup", null, 1, 125, PortionSource.Usda)],
        },
        new Food("garlic", "Garlic", [], FoodCategory.Vegetable, FoodAisle.Produce),
        new Food(
            "chicken-thigh",
            "Chicken thigh",
            [],
            FoodCategory.Poultry,
            FoodAisle.MeatAndSeafood
        ),
        new Food("rice", "Rice", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings),
        new Food("fish", "Fish", [], FoodCategory.Seafood, FoodAisle.MeatAndSeafood),
        new Food("apple", "Apple", [], FoodCategory.Fruit, FoodAisle.Produce),
        new Food("beef", "Beef", [], FoodCategory.Meat, FoodAisle.MeatAndSeafood),
    ]);

    private static IngredientLine Line(string text, string food, Quantity? quantity) =>
        new(Guid.NewGuid(), text, quantity, food, null);

    private static PantryStock Stock(
        string food,
        StockState state = StockState.Have,
        Quantity? amount = null,
        DateOnly? useBy = null
    ) => new(Guid.NewGuid(), food, state, amount, useBy);

    private static HouseholdPantry Pantry(PantryStock[] fridge, params PantryStock[] cupboard) =>
        new([new(Fridge, "Fridge", fridge), new(Cupboard, "Cupboard", cupboard)]);

    private static IReadOnlyList<PantryUseRow> Propose(
        HouseholdPantry pantry,
        Rational scale,
        params IngredientLine[] lines
    ) => PantryUseProposal.Propose(lines, scale, pantry, Catalogue).Rows;

    private static Quantity Count(long n) => Quantity.Exact(n);

    [Test]
    public async Task Eggs_with_an_exact_amount_are_proposed_with_what_is_left_at_the_cooked_scale()
    {
        var eggs = Stock("egg", amount: Count(12));

        var rows = Propose(Pantry([eggs]), 2, Line("2 eggs", "egg", Count(2)));

        var row = rows.Single();
        await Assert.That(row.StockId).IsEqualTo(eggs.Id);
        await Assert.That(row.FoodName).IsEqualTo("Egg");
        await Assert.That(row.LocationName).IsEqualTo("Fridge");
        await Assert
            .That(row.Before)
            .IsEqualTo(new PantryStockValues(StockState.Have, Count(12), null));
        await Assert
            .That(row.After)
            .IsEqualTo(new PantryStockValues(StockState.Have, Count(8), null));
        await Assert.That(row.Used).IsEqualTo(Count(4));
        await Assert.That(row.Estimate).IsFalse();
    }

    [Test]
    public async Task Flour_kept_by_weight_and_used_by_the_cup_is_an_estimate()
    {
        var flour = Stock("flour", amount: Quantity.Exact(1, Unit.Kilogram));

        var row = Propose(
                Pantry([], flour),
                1,
                Line("1 cup flour", "flour", Quantity.Exact(1, Unit.Cup))
            )
            .Single();

        await Assert
            .That(row.After.Amount)
            .IsEqualTo(Quantity.Exact(new Rational(7, 8), Unit.Kilogram));
        await Assert.That(row.Estimate).IsTrue();
    }

    [Test]
    public async Task More_used_than_held_proposes_out_with_no_amount_and_no_date()
    {
        var eggs = Stock("egg", amount: Count(2), useBy: new DateOnly(2026, 12, 20));

        var row = Propose(Pantry([eggs]), 1, Line("3 eggs", "egg", Count(3))).Single();

        await Assert.That(row.After).IsEqualTo(new PantryStockValues(StockState.Out, null, null));
    }

    [Test]
    public async Task A_low_stock_with_an_amount_stays_low_while_something_is_left()
    {
        var eggs = Stock("egg", StockState.Low, Count(4));

        var row = Propose(Pantry([eggs]), 1, Line("1 egg", "egg", Count(1))).Single();

        await Assert
            .That(row.After)
            .IsEqualTo(new PantryStockValues(StockState.Low, Count(3), null));
    }

    [Test]
    public async Task Garlic_kept_as_a_plain_count_stays_when_the_line_counts_cloves()
    {
        var garlic = Stock("garlic", amount: Count(3));

        var row = Propose(Pantry([garlic]), 1, Line("2 cloves garlic", "garlic", Count(2)))
            .Single();

        await Assert.That(row.After).IsEqualTo(row.Before);
        await Assert.That(row.Used).IsNull();
    }

    [Test]
    public async Task Fresh_foods_with_no_amount_step_down_and_others_stay()
    {
        var rows = Propose(
            Pantry(
                [
                    Stock("chicken-thigh"),
                    Stock("fish", StockState.Low, useBy: new DateOnly(2026, 12, 20)),
                    Stock("apple"),
                    Stock("beef"),
                    Stock("garlic"),
                ],
                Stock("rice")
            ),
            1,
            Line("4 chicken thighs", "chicken-thigh", Count(4)),
            Line("1 fish", "fish", Count(1)),
            Line("1 apple", "apple", Count(1)),
            Line("1 lb beef", "beef", Quantity.Exact(1, Unit.Pound)),
            Line("1 garlic", "garlic", Count(1)),
            Line("1 cup rice", "rice", Quantity.Exact(1, Unit.Cup))
        );

        await Assert
            .That(rows.ToDictionary(r => r.FoodName, r => r.After.State))
            .IsEquivalentTo(
                new Dictionary<string, StockState>
                {
                    ["Chicken thigh"] = StockState.Low,
                    ["Fish"] = StockState.Out,
                    ["Apple"] = StockState.Low,
                    ["Beef"] = StockState.Low,
                    ["Garlic"] = StockState.Low,
                    ["Rice"] = StockState.Have,
                }
            );
        await Assert.That(rows.Single(r => r.FoodName == "Fish").After.UseBy).IsNull();
        await Assert.That(rows.All(r => r.Used is null)).IsTrue();
    }

    [Test]
    public async Task Foods_with_no_text_unknown_to_the_catalogue_or_not_on_hand_are_left_out()
    {
        var rows = Propose(
            Pantry([Stock("chicken-thigh", StockState.Out), Stock("apple")]),
            1,
            Line("", "apple", Count(1)),
            Line("1 dragon fruit", "dragon fruit", Count(1)),
            Line("1 chicken thigh", "chicken-thigh", Count(1)),
            Line("1 rice", "rice", Count(1))
        );

        await Assert.That(rows.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_food_of_several_lines_is_proposed_once_with_every_line_counted()
    {
        var eggs = Stock("egg", amount: Count(12));

        var rows = Propose(
            Pantry([eggs]),
            1,
            Line("2 eggs", "egg", Count(2)),
            Line("1 egg, beaten", "egg", Count(1))
        );

        await Assert.That(rows.Count).IsEqualTo(1);
        await Assert.That(rows[0].After.Amount).IsEqualTo(Count(9));
    }

    [Test]
    public async Task A_food_in_several_locations_is_proposed_from_the_stock_with_the_earliest_use_by_date()
    {
        var later = Stock("chicken-thigh", useBy: new DateOnly(2026, 12, 25));
        var sooner = Stock("chicken-thigh", useBy: new DateOnly(2026, 12, 19));
        var none = Stock("chicken-thigh");

        var row = Propose(
                Pantry([none, later], sooner),
                1,
                Line("1 chicken thigh", "chicken-thigh", Count(1))
            )
            .Single();

        await Assert.That(row.StockId).IsEqualTo(sooner.Id);
        await Assert.That(row.LocationName).IsEqualTo("Cupboard");
    }

    [Test]
    public async Task With_no_dates_the_first_stock_in_the_households_location_order_is_proposed()
    {
        var first = Stock("chicken-thigh");
        var second = Stock("chicken-thigh", StockState.Low);

        var row = Propose(
                Pantry([first], second),
                1,
                Line("1 chicken thigh", "chicken-thigh", Count(1))
            )
            .Single();

        await Assert.That(row.StockId).IsEqualTo(first.Id);
    }

    [Test]
    public async Task A_stock_that_is_out_is_not_the_one_proposed_when_another_is_on_hand()
    {
        var out_ = Stock("chicken-thigh", StockState.Out);
        var have = Stock("chicken-thigh");

        var row = Propose(
                Pantry([out_], have),
                1,
                Line("1 chicken thigh", "chicken-thigh", Count(1))
            )
            .Single();

        await Assert.That(row.StockId).IsEqualTo(have.Id);
    }

    [Test]
    public async Task Rows_with_a_change_come_first_then_the_others_each_in_recipe_order()
    {
        var rows = Propose(
            Pantry([
                Stock("rice"),
                Stock("chicken-thigh"),
                Stock("salt"),
                Stock("apple"),
                Stock("egg", amount: Count(6)),
            ]),
            1,
            Line("1 rice", "rice", Count(1)),
            Line("1 chicken thigh", "chicken-thigh", Count(1)),
            Line("1 salt", "salt", Count(1)),
            Line("1 apple", "apple", Count(1)),
            Line("2 eggs", "egg", Count(2))
        );

        await Assert
            .That(rows.Select(r => r.FoodName))
            .IsEquivalentTo(
                ["Chicken thigh", "Apple", "Egg", "Rice", "Salt"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }
}
