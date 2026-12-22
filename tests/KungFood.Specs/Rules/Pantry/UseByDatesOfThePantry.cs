using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class UseByDatesOfThePantry
{
    private static readonly Guid Freezer = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid Fridge = Guid.Parse("00000000-0000-4000-8000-00000000000b");
    private static readonly Guid Milk = Guid.Parse("00000000-0000-4000-8000-0000000000c1");
    private static readonly DateOnly Friday = new(2026, 12, 18);

    private static HouseholdPantry WithMilk =>
        PantryRules
            .AddStock(
                new HouseholdPantry([new(Freezer, "Freezer", []), new(Fridge, "Fridge", [])]),
                Fridge,
                Milk,
                "milk",
                StockState.Have,
                null
            )
            .Changed!;

    private static PantryStock FindMilk(HouseholdPantry pantry) =>
        pantry.Locations.SelectMany(l => l.Stock).Single(s => s.Id == Milk);

    private static HouseholdPantry DatePantryStock(HouseholdPantry pantry, DateOnly? on = null) =>
        PantryRules.SetUseBy(pantry, Milk, on ?? Friday).Changed!;

    [Test]
    public async Task A_stock_has_no_date_until_one_is_set_and_it_can_be_changed_and_cleared()
    {
        var set = DatePantryStock(WithMilk);
        var changed = DatePantryStock(set, Friday.AddDays(1));
        var cleared = PantryRules.SetUseBy(changed, Milk, null).Changed!;

        await Assert.That(FindMilk(WithMilk).UseBy).IsNull();
        await Assert.That(FindMilk(set).UseBy).IsEqualTo(Friday);
        await Assert.That(FindMilk(changed).UseBy).IsEqualTo(Friday.AddDays(1));
        await Assert.That(FindMilk(cleared).UseBy).IsNull();
    }

    [Test]
    public async Task Setting_the_date_a_stock_has_or_clearing_none_changes_nothing()
    {
        await Assert
            .That(PantryRules.SetUseBy(DatePantryStock(WithMilk), Milk, Friday))
            .IsEqualTo(PantryChange.Unchanged);
        await Assert
            .That(PantryRules.SetUseBy(WithMilk, Milk, null))
            .IsEqualTo(PantryChange.Unchanged);
    }

    [Test]
    public async Task A_date_is_from_the_start_of_2000_to_the_end_of_2100_and_a_past_date_is_allowed()
    {
        var first = PantryRules.SetUseBy(WithMilk, Milk, new DateOnly(2000, 1, 1));
        var last = PantryRules.SetUseBy(WithMilk, Milk, new DateOnly(2100, 12, 31));
        var before = PantryRules.SetUseBy(WithMilk, Milk, new DateOnly(1999, 12, 31));
        var after = PantryRules.SetUseBy(WithMilk, Milk, new DateOnly(2101, 1, 1));

        await Assert.That(first.Problem).IsNull();
        await Assert.That(last.Problem).IsNull();
        await Assert.That(before.Problem).IsEqualTo(PantryProblem.UseByInvalid);
        await Assert.That(after.Problem).IsEqualTo(PantryProblem.UseByInvalid);
    }

    [Test]
    public async Task A_date_goes_only_on_a_stock_that_exists_and_is_not_out()
    {
        var out_ = PantryRules.SetState(WithMilk, Milk, StockState.Out).Changed!;

        await Assert
            .That(PantryRules.SetUseBy(out_, Milk, Friday).Problem)
            .IsEqualTo(PantryProblem.UseByInvalid);
        await Assert
            .That(PantryRules.SetUseBy(WithMilk, Guid.NewGuid(), Friday).Problem)
            .IsEqualTo(PantryProblem.NoSuchStock);
    }

    [Test]
    public async Task Marking_a_stock_out_clears_its_date_and_marking_it_have_again_does_not_bring_it_back()
    {
        var low = PantryRules.SetState(DatePantryStock(WithMilk), Milk, StockState.Low).Changed!;
        var out_ = PantryRules.SetState(low, Milk, StockState.Out).Changed!;
        var have = PantryRules.SetState(out_, Milk, StockState.Have).Changed!;

        await Assert.That(FindMilk(low).UseBy).IsEqualTo(Friday);
        await Assert.That(FindMilk(out_).UseBy).IsNull();
        await Assert.That(FindMilk(have).UseBy).IsNull();
    }

    [Test]
    public async Task Moving_a_stock_keeps_its_date()
    {
        var moved = PantryRules.MoveStock(DatePantryStock(WithMilk), Milk, Freezer).Changed!;

        await Assert.That(FindMilk(moved).UseBy).IsEqualTo(Friday);
    }

    [Test]
    public async Task Stocking_a_food_adds_it_with_no_date_and_leaves_the_date_of_one_that_is_there()
    {
        var low = PantryRules.SetState(DatePantryStock(WithMilk), Milk, StockState.Low).Changed!;

        var stocked = PantryRules
            .StockFoods(
                low,
                [new PantryPlacement(Fridge, "milk"), new PantryPlacement(Fridge, "rice")],
                Guid.NewGuid
            )
            .Changed!;

        await Assert.That(FindMilk(stocked).UseBy).IsEqualTo(Friday);
        await Assert.That(FindMilk(stocked).State).IsEqualTo(StockState.Have);
        await Assert
            .That(stocked.Locations[1].Stock.Single(s => s.FoodId == "rice").UseBy)
            .IsNull();
    }

    [Test]
    public async Task The_dates_of_a_food_are_its_soonest_one_from_today_and_the_last_day_it_is_on_hand()
    {
        var today = new DateOnly(2026, 12, 16);
        var pantry = new HouseholdPantry([
            new(
                Fridge,
                "Fridge",
                [
                    new(Guid.NewGuid(), "milk", StockState.Have, null, today.AddDays(-3)),
                    new(Guid.NewGuid(), "spinach", StockState.Low, null, today.AddDays(2)),
                    new(Guid.NewGuid(), "butter", StockState.Out, null),
                    new(Guid.NewGuid(), "jam", StockState.Have, null),
                ]
            ),
            new(
                Freezer,
                "Freezer",
                [
                    new(Guid.NewGuid(), "milk", StockState.Have, null, today.AddDays(5)),
                    new(Guid.NewGuid(), "spinach", StockState.Have, null, today.AddDays(9)),
                    new(Guid.NewGuid(), "jam", StockState.Have, null, today),
                ]
            ),
        ]);

        var dates = PantryRules.FindUseByDates(pantry, today);

        await Assert.That(dates.ContainsKey("butter")).IsFalse();
        await Assert
            .That(dates["milk"])
            .IsEqualTo(new FoodUseBy(today.AddDays(5), today.AddDays(5)));
        await Assert
            .That(dates["spinach"])
            .IsEqualTo(new FoodUseBy(today.AddDays(2), today.AddDays(9)));
        await Assert.That(dates["jam"]).IsEqualTo(new FoodUseBy(today, null));
    }

    [Test]
    public async Task A_food_with_only_past_dates_has_no_soonest_date_but_a_last_day()
    {
        var today = new DateOnly(2026, 12, 16);
        var pantry = new HouseholdPantry([
            new(
                Fridge,
                "Fridge",
                [new(Guid.NewGuid(), "milk", StockState.Have, null, today.AddDays(-1))]
            ),
        ]);

        await Assert
            .That(PantryRules.FindUseByDates(pantry, today)["milk"])
            .IsEqualTo(new FoodUseBy(null, today.AddDays(-1)));
    }
}
