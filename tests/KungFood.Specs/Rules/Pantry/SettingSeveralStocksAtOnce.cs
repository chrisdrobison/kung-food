using KungFood.Domain.Pantry;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Pantry;

public class SettingSeveralStocksAtOnce
{
    private static readonly Guid Fridge = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Eggs = Guid.Parse("00000000-0000-4000-8000-0000000000c1");
    private static readonly Guid Milk = Guid.Parse("00000000-0000-4000-8000-0000000000c2");
    private static readonly DateOnly Friday = new(2026, 12, 18);

    private static readonly HouseholdPantry Pantry = new([
        new(
            Fridge,
            "Fridge",
            [
                new PantryStock(Eggs, "egg", StockState.Have, Quantity.Exact(12), Friday),
                new PantryStock(Milk, "milk", StockState.Low, null),
            ]
        ),
    ]);

    private static PantryStock FindStock(HouseholdPantry pantry, Guid id) =>
        pantry.Locations.SelectMany(l => l.Stock).Single(s => s.Id == id);

    [Test]
    public async Task Each_entry_replaces_the_state_amount_and_date_of_its_stock()
    {
        var change = PantryRules.SetStocks(
            Pantry,
            [
                new PantryStockEntry(Eggs, StockState.Low, Quantity.Exact(8), null),
                new PantryStockEntry(Milk, StockState.Out, null, null),
            ]
        );

        await Assert.That(change.Problem).IsNull();
        await Assert
            .That(FindStock(change.Changed!, Eggs))
            .IsEqualTo(new PantryStock(Eggs, "egg", StockState.Low, Quantity.Exact(8), null));
        await Assert.That(FindStock(change.Changed!, Milk).State).IsEqualTo(StockState.Out);
    }

    [Test]
    public async Task Entries_that_match_what_is_there_change_nothing()
    {
        var change = PantryRules.SetStocks(
            Pantry,
            [new PantryStockEntry(Eggs, StockState.Have, Quantity.Exact(12), Friday)]
        );

        await Assert.That(change).IsEqualTo(PantryChange.Unchanged);
    }

    [Test]
    public async Task One_to_100_entries_each_stock_once_are_allowed()
    {
        var none = PantryRules.SetStocks(Pantry, []);
        var twice = PantryRules.SetStocks(
            Pantry,
            [
                new PantryStockEntry(Eggs, StockState.Low, null, null),
                new PantryStockEntry(Eggs, StockState.Out, null, null),
            ]
        );
        var many = PantryRules.SetStocks(
            Pantry,
            [
                .. Enumerable
                    .Range(0, 101)
                    .Select(_ => new PantryStockEntry(Guid.NewGuid(), StockState.Low, null, null)),
            ]
        );

        await Assert.That(none.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
        await Assert.That(twice.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
        await Assert.That(many.Problem).IsEqualTo(PantryProblem.EntriesInvalid);
    }

    [Test]
    public async Task An_unknown_stock_refuses_the_whole_change()
    {
        var change = PantryRules.SetStocks(
            Pantry,
            [
                new PantryStockEntry(Eggs, StockState.Low, null, null),
                new PantryStockEntry(Guid.NewGuid(), StockState.Low, null, null),
            ]
        );

        await Assert.That(change.Problem).IsEqualTo(PantryProblem.NoSuchStock);
        await Assert.That(change.Changed).IsNull();
    }

    [Test]
    public async Task A_date_out_of_range_or_on_a_stock_set_to_out_refuses_the_whole_change()
    {
        var early = PantryRules.SetStocks(
            Pantry,
            [new PantryStockEntry(Eggs, StockState.Have, null, new DateOnly(1999, 12, 31))]
        );
        var onOut = PantryRules.SetStocks(
            Pantry,
            [
                new PantryStockEntry(Milk, StockState.Low, null, null),
                new PantryStockEntry(Eggs, StockState.Out, null, Friday),
            ]
        );

        await Assert.That(early.Problem).IsEqualTo(PantryProblem.UseByInvalid);
        await Assert.That(onOut.Problem).IsEqualTo(PantryProblem.UseByInvalid);
    }
}
