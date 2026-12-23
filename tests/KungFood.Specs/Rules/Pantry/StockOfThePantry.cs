using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Pantry;

public class StockOfThePantry
{
    private static readonly Guid Freezer = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Fridge = Guid.Parse("00000000-0000-4000-8000-00000000000b");
    private static readonly Guid Stock = Guid.Parse("00000000-0000-4000-8000-0000000000c1");

    private static HouseholdPantry TwoLocations =>
        new([new(Freezer, "Freezer", []), new(Fridge, "Fridge", [])]);

    private static HouseholdPantry WithPeas =>
        PantryRules.AddStock(TwoLocations, Freezer, Stock, "peas", StockState.Have, null).Changed!;

    [Test]
    public async Task A_food_is_stocked_once_per_location_and_may_be_in_several_locations()
    {
        var again = PantryRules.AddStock(
            WithPeas,
            Freezer,
            Guid.NewGuid(),
            "peas",
            StockState.Low,
            null
        );
        var elsewhere = PantryRules.AddStock(
            WithPeas,
            Fridge,
            Guid.NewGuid(),
            "peas",
            StockState.Low,
            null
        );

        await Assert.That(again.Problem).IsEqualTo(PantryProblem.FoodAlreadyStocked);
        await Assert.That(elsewhere.Changed!.Locations.Sum(l => l.Stock.Count)).IsEqualTo(2);
    }

    [Test]
    public async Task Stock_goes_only_in_a_location_that_exists()
    {
        var change = PantryRules.AddStock(
            TwoLocations,
            Guid.NewGuid(),
            Stock,
            "peas",
            StockState.Have,
            null
        );

        await Assert.That(change.Problem).IsEqualTo(PantryProblem.NoSuchLocation);
    }

    [Test]
    public async Task The_state_changes_and_a_state_already_held_changes_nothing()
    {
        var low = PantryRules.SetState(WithPeas, Stock, StockState.Low);

        await Assert.That(low.Changed!.Locations[0].Stock.Single().State).IsEqualTo(StockState.Low);
        await Assert
            .That(PantryRules.SetState(WithPeas, Stock, StockState.Have))
            .IsEqualTo(PantryChange.Unchanged);
        await Assert
            .That(PantryRules.SetState(WithPeas, Guid.NewGuid(), StockState.Out).Problem)
            .IsEqualTo(PantryProblem.NoSuchStock);
    }

    [Test]
    public async Task An_amount_is_kept_exactly_and_can_be_cleared()
    {
        PantryRules.TryParseAmount(3, 2, "kg", out var amount);

        var set = PantryRules.SetAmount(WithPeas, Stock, amount).Changed!;
        var cleared = PantryRules.SetAmount(set, Stock, null).Changed!;

        await Assert
            .That(set.Locations[0].Stock.Single().Amount)
            .IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Kilogram));
        await Assert.That(cleared.Locations[0].Stock.Single().Amount).IsNull();
    }

    [Test]
    public async Task A_stock_moves_with_its_id_state_and_amount_and_is_added_last_in_the_other_location()
    {
        PantryRules.TryParseAmount(2, 1, "cup", out var amount);
        var lowAndMeasured = PantryRules
            .SetAmount(
                PantryRules.SetState(WithPeas, Stock, StockState.Low).Changed!,
                Stock,
                amount
            )
            .Changed!;
        var withRice = PantryRules
            .AddStock(lowAndMeasured, Fridge, Guid.NewGuid(), "rice", StockState.Have, null)
            .Changed!;

        var moved = PantryRules.MoveStock(withRice, Stock, Fridge).Changed!;

        await Assert.That(moved.Locations[0].Stock).IsEmpty();
        await Assert
            .That(moved.Locations[1].Stock.Select(s => s.FoodId!))
            .IsEquivalentTo(["rice", "peas"]);
        await Assert
            .That(moved.Locations[1].Stock[^1])
            .IsEqualTo(new PantryStock(Stock, "peas", StockState.Low, amount));
    }

    [Test]
    public async Task A_stock_does_not_move_to_where_its_food_is_already_stocked_or_to_where_it_is_or_to_nowhere()
    {
        var both = PantryRules
            .AddStock(WithPeas, Fridge, Guid.NewGuid(), "peas", StockState.Out, null)
            .Changed!;

        await Assert
            .That(PantryRules.MoveStock(both, Stock, Fridge).Problem)
            .IsEqualTo(PantryProblem.FoodAlreadyStocked);
        await Assert
            .That(PantryRules.MoveStock(WithPeas, Stock, Freezer))
            .IsEqualTo(PantryChange.Unchanged);
        await Assert
            .That(PantryRules.MoveStock(WithPeas, Stock, Guid.NewGuid()).Problem)
            .IsEqualTo(PantryProblem.NoSuchLocation);
        await Assert
            .That(PantryRules.MoveStock(WithPeas, Guid.NewGuid(), Fridge).Problem)
            .IsEqualTo(PantryProblem.NoSuchStock);
    }

    [Test]
    public async Task Removing_a_stock_leaves_the_location()
    {
        var removed = PantryRules.RemoveStock(WithPeas, Stock).Changed!;

        await Assert.That(removed.Locations[0].Stock).IsEmpty();
        await Assert
            .That(PantryRules.RemoveStock(removed, Stock).Problem)
            .IsEqualTo(PantryProblem.NoSuchStock);
    }

    [Test]
    [Arguments(null, null, null, true)]
    [Arguments(3L, 2L, "kg", true)]
    [Arguments(12L, 1L, null, true)]
    [Arguments(0L, 1L, "g", false)]
    [Arguments(-1L, 2L, "g", false)]
    [Arguments(1L, 0L, "g", false)]
    [Arguments(1L, null, "g", false)]
    [Arguments(null, null, "g", false)]
    [Arguments(1L, 1L, "bushel", false)]
    [Arguments(1_000_000_001L, 1L, "g", false)]
    public async Task An_amount_is_none_or_an_exact_fraction_above_0_with_a_known_unit_or_none(
        long? numerator,
        long? denominator,
        string? unit,
        bool valid
    )
    {
        await Assert
            .That(PantryRules.TryParseAmount(numerator, denominator, unit, out _))
            .IsEqualTo(valid);
    }

    [Test]
    public async Task The_view_lists_foods_by_name_in_each_location_in_the_households_order()
    {
        var pantry = new HouseholdPantry(
            [
                new(
                    Fridge,
                    "Fridge",
                    [new(Guid.NewGuid(), "no-longer-known", StockState.Out, null)]
                ),
                new(
                    Freezer,
                    "Freezer",
                    [
                        new(Guid.NewGuid(), "peas", StockState.Have, null),
                        new(Guid.NewGuid(), "corn", StockState.Low, null),
                    ]
                ),
            ],
            4
        );
        var catalogue = new FoodCatalogue([
            new Food("peas", "Peas", [], FoodCategory.Vegetable, FoodAisle.Produce),
            new Food("corn", "Corn", [], FoodCategory.Vegetable, FoodAisle.Produce),
        ]);

        var view = PantryRules.BuildView(pantry, catalogue);

        await Assert.That(view.Version).IsEqualTo(4);
        await Assert.That(view.Locations.Select(l => l.Name)).IsEquivalentTo(["Fridge", "Freezer"]);
        await Assert
            .That(view.Locations[1].Stock.Select(s => s.Name))
            .IsEquivalentTo(["Corn", "Peas"]);
        await Assert.That(view.Locations[0].Stock.Single().Name).IsEqualTo("no-longer-known");
    }
}
