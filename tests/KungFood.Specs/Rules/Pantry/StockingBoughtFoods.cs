using KungFood.Domain.Pantry;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Pantry;

public class StockingBoughtFoods
{
    private static readonly Guid Freezer = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Cupboard = Guid.Parse("00000000-0000-4000-8000-00000000000b");

    private static HouseholdPantry CreatePantry(
        StockState peas = StockState.Out,
        Quantity? flour = null
    ) =>
        new([
            new(Freezer, "Freezer", [new(Guid.NewGuid(), "green-pea", peas, null)]),
            new(Cupboard, "Cupboard", [new(Guid.NewGuid(), "flour", StockState.Low, flour)]),
        ]);

    private static HouseholdPantry GetChangedPantry(PantryChange change) => change.Changed!;

    private static PantryStock CreateStock(HouseholdPantry pantry, Guid location, string food) =>
        pantry.Locations.Single(l => l.Id == location).Stock.Single(s => s.FoodId == food);

    [Test]
    public async Task A_food_out_or_low_becomes_have_where_it_is_stocked()
    {
        var change = PantryRules.StockFoods(
            CreatePantry(),
            [new(Freezer, "green-pea"), new(Cupboard, "flour")],
            Guid.NewGuid
        );

        await Assert
            .That(CreateStock(GetChangedPantry(change), Freezer, "green-pea").State)
            .IsEqualTo(StockState.Have);
        await Assert
            .That(CreateStock(GetChangedPantry(change), Cupboard, "flour").State)
            .IsEqualTo(StockState.Have);
    }

    [Test]
    public async Task A_food_not_in_the_location_is_added_as_have_last_and_stock_elsewhere_is_left()
    {
        var change = PantryRules.StockFoods(CreatePantry(), [new(Cupboard, "rice")], Guid.NewGuid);

        var cupboard = GetChangedPantry(change).Locations.Single(l => l.Id == Cupboard);
        await Assert.That(cupboard.Stock.Select(s => s.FoodId)).IsEquivalentTo(["flour", "rice"]);
        await Assert
            .That(CreateStock(GetChangedPantry(change), Cupboard, "rice").State)
            .IsEqualTo(StockState.Have);
        await Assert.That(CreateStock(GetChangedPantry(change), Cupboard, "rice").Amount).IsNull();
        await Assert
            .That(CreateStock(GetChangedPantry(change), Cupboard, "flour").State)
            .IsEqualTo(StockState.Low);
        await Assert
            .That(CreateStock(GetChangedPantry(change), Freezer, "green-pea").State)
            .IsEqualTo(StockState.Out);
    }

    [Test]
    public async Task An_exact_amount_already_on_the_stock_is_left_as_it_is()
    {
        var amount = Quantity.Exact(new Rational(3, 2), Unit.Kilogram);

        var change = PantryRules.StockFoods(
            CreatePantry(flour: amount),
            [new(Cupboard, "flour")],
            Guid.NewGuid
        );

        var flour = CreateStock(GetChangedPantry(change), Cupboard, "flour");
        await Assert.That(flour.State).IsEqualTo(StockState.Have);
        await Assert.That(flour.Amount).IsEqualTo(amount);
    }

    [Test]
    public async Task Stock_that_is_already_have_changes_nothing()
    {
        var change = PantryRules.StockFoods(
            CreatePantry(peas: StockState.Have),
            [new(Freezer, "green-pea")],
            Guid.NewGuid
        );

        await Assert.That(change).IsEqualTo(PantryChange.Unchanged);
    }

    [Test]
    public async Task A_location_that_does_not_exist_refuses_all_of_it()
    {
        var change = PantryRules.StockFoods(
            CreatePantry(),
            [new(Freezer, "green-pea"), new(Guid.NewGuid(), "rice")],
            Guid.NewGuid
        );

        await Assert.That(change.Problem).IsEqualTo(PantryProblem.NoSuchLocation);
    }

    [Test]
    public async Task One_to_100_entries_each_food_once_per_location_are_taken_and_nothing_else()
    {
        var none = PantryRules.StockFoods(CreatePantry(), [], Guid.NewGuid);
        var twice = PantryRules.StockFoods(
            CreatePantry(),
            [new(Freezer, "rice"), new(Freezer, "rice")],
            Guid.NewGuid
        );
        var twiceWithBarcodes = PantryRules.StockFoods(
            CreatePantry(),
            [new(Freezer, "rice", "5000157024671"), new(Freezer, "rice", "96385074")],
            Guid.NewGuid
        );
        var twoPlaces = PantryRules.StockFoods(
            CreatePantry(),
            [new(Freezer, "rice"), new(Cupboard, "rice")],
            Guid.NewGuid
        );
        var hundred = Enumerable.Range(0, 100).Select(n => new PantryPlacement(Freezer, $"f{n}"));
        var tooMany = PantryRules.StockFoods(
            CreatePantry(),
            [.. hundred, new(Freezer, "f100")],
            Guid.NewGuid
        );
        var most = PantryRules.StockFoods(CreatePantry(), [.. hundred], Guid.NewGuid);

        await Assert.That(none.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
        await Assert.That(twice.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
        await Assert.That(twiceWithBarcodes.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
        await Assert.That(tooMany.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
        await Assert.That(twoPlaces.Problem).IsNull();
        await Assert.That(most.Problem).IsNull();
    }
}
