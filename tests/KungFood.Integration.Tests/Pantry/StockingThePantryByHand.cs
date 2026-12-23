using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class StockingThePantryByHand
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_new_household_has_no_locations()
    {
        var sam = await App.CreateHouseholdAsync();

        var pantry = await App.GetPantryAsync(sam);

        await Assert.That(pantry.Locations).IsEmpty();
        await Assert.That(pantry.Version).IsEqualTo(0);
    }

    [Test]
    public async Task Peas_added_as_have_to_the_Freezer_are_listed_under_it_with_their_catalogue_name()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await App.AddLocation(sam, " Freezer ");
        var freezer = made.Value.FindLocation("Freezer");

        await App.Stock(sam, freezer.Id, "green-pea");

        var peas = (await App.GetPantryAsync(sam)).FindStock("Freezer", "green-pea");
        await Assert.That(peas.Name).IsEqualTo("Green pea");
        await Assert.That(peas.Stock.State).IsEqualTo(StockState.Have);
        await Assert.That(peas.Stock.Amount).IsNull();
    }

    [Test]
    public async Task Changing_the_state_is_seen_by_the_next_read_of_the_household()
    {
        var sam = await App.CreateHouseholdAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");
        var stocked = await App.Stock(sam, freezer.Id, "green-pea");

        await App.Send<Result<PantryView>>(
            new SetPantryStockState(
                sam,
                stocked.Value.FindStock("Freezer", "green-pea").Stock.Id,
                StockState.Low
            )
        );

        await Assert
            .That((await App.GetPantryAsync(sam)).FindStock("Freezer", "green-pea").Stock.State)
            .IsEqualTo(StockState.Low);
    }

    [Test]
    public async Task A_moved_stock_keeps_its_state_and_amount_and_is_gone_from_the_old_location()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddLocation(sam, "Freezer");
        var made = await App.AddLocation(sam, "Fridge");
        var freezer = made.Value.FindLocation("Freezer");
        var fridge = made.Value.FindLocation("Fridge");
        var stocked = await App.Stock(
            sam,
            freezer.Id,
            "green-pea",
            StockState.Low,
            numerator: 2,
            denominator: 1,
            unit: "cup"
        );
        var peas = stocked.Value.FindStock("Freezer", "green-pea").Stock;

        var moved = await App.Send<Result<PantryView>>(
            new MovePantryStock(sam, peas.Id, fridge.Id)
        );

        var pantry = await App.GetPantryAsync(sam);
        await Assert.That(moved.Value.Version).IsEqualTo(stocked.Value.Version + 1);
        await Assert.That(pantry.FindLocation("Freezer").Stock).IsEmpty();
        await Assert.That(pantry.FindStock("Fridge", "green-pea").Stock).IsEqualTo(peas);
    }

    [Test]
    public async Task An_amount_of_one_and_a_half_kilograms_is_read_back_exactly_and_can_be_cleared()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.FindLocation("Cupboard");

        var stocked = await App.Stock(
            sam,
            cupboard.Id,
            "flour",
            numerator: 3,
            denominator: 2,
            unit: "kg"
        );

        var amount = (await App.GetPantryAsync(sam)).FindStock("Cupboard", "flour").Stock.Amount;
        await Assert.That(amount).IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Kilogram));
        var id = stocked.Value.FindStock("Cupboard", "flour").Stock.Id;
        await App.Send<Result<PantryView>>(new SetPantryStockAmount(sam, id, null, null, null));
        await Assert
            .That((await App.GetPantryAsync(sam)).FindStock("Cupboard", "flour").Stock.Amount)
            .IsNull();
    }

    [Test]
    public async Task A_use_by_date_is_read_back_by_the_next_read_and_changes_the_version_once()
    {
        var sam = await App.CreateHouseholdAsync();
        var fridge = (await App.AddLocation(sam, "Fridge")).Value.FindLocation("Fridge");
        var milk = (await App.Stock(sam, fridge.Id, "milk"))
            .Value.FindStock("Fridge", "milk")
            .Stock.Id;
        var friday = new DateOnly(2026, 12, 18);

        var set = await App.Send<Result<PantryView>>(new SetPantryStockUseBy(sam, milk, friday));
        var again = await App.Send<Result<PantryView>>(new SetPantryStockUseBy(sam, milk, friday));
        var refused = await App.Send<Result<PantryView>>(
            new SetPantryStockUseBy(sam, milk, new DateOnly(1999, 12, 31))
        );

        await Assert
            .That((await App.GetPantryAsync(sam)).FindStock("Fridge", "milk").Stock.UseBy)
            .IsEqualTo(friday);
        await Assert.That(set.Value.Version).IsEqualTo(3);
        await Assert.That(again.Value.Version).IsEqualTo(3);
        await Assert.That(refused.IsFailed).IsTrue();
    }

    [Test]
    public async Task One_food_may_be_in_several_locations_but_only_once_in_each()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddLocation(sam, "Freezer");
        var both = (await App.AddLocation(sam, "Fridge")).Value;

        await App.Stock(sam, both.FindLocation("Freezer").Id, "milk");
        var elsewhere = await App.Stock(sam, both.FindLocation("Fridge").Id, "milk");
        var twice = await App.Stock(sam, both.FindLocation("Fridge").Id, "milk", StockState.Low);

        await Assert.That(elsewhere.IsSuccess).IsTrue();
        await Assert.That(twice.HasError<PantryFoodAlreadyStocked>()).IsTrue();
    }

    [Test]
    public async Task Stock_is_refused_for_an_unknown_food_a_bad_amount_and_a_missing_location()
    {
        var sam = await App.CreateHouseholdAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");

        var unknown = await App.Stock(sam, freezer.Id, "unobtainium");
        var noFood = await App.Stock(sam, freezer.Id, null);
        var badAmount = await App.Stock(sam, freezer.Id, "green-pea", numerator: 0, denominator: 1);
        var noLocation = await App.Stock(sam, Guid.NewGuid(), "green-pea");

        await Assert.That(unknown.HasError<PantryFoodUnknown>()).IsTrue();
        await Assert.That(noFood.HasError<PantryItemNameInvalid>()).IsTrue();
        await Assert.That(badAmount.HasError<PantryAmountInvalid>()).IsTrue();
        await Assert.That(noLocation.HasError<NoSuchPantryLocation>()).IsTrue();
        await Assert.That((await App.GetPantryAsync(sam)).FindLocation("Freezer").Stock).IsEmpty();
    }

    [Test]
    public async Task Locations_are_renamed_reordered_and_removed_with_their_stock()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddLocation(sam, "Freezer");
        var made = (await App.AddLocation(sam, "Fridge")).Value;
        var freezer = made.FindLocation("Freezer");
        var fridge = made.FindLocation("Fridge");
        await App.Stock(sam, freezer.Id, "green-pea");

        var renamed = await App.Send<Result<PantryView>>(
            new RenamePantryLocation(sam, freezer.Id, "Deep freeze")
        );
        var taken = await App.Send<Result<PantryView>>(
            new RenamePantryLocation(sam, fridge.Id, "deep FREEZE")
        );
        var moved = await App.Send<Result<PantryView>>(
            new ReorderPantryLocations(sam, [fridge.Id, freezer.Id])
        );
        var removed = await App.Send<Result<PantryView>>(new RemovePantryLocation(sam, freezer.Id));

        await Assert
            .That(renamed.Value.Locations.Select(l => l.Name))
            .IsEquivalentTo(["Deep freeze", "Fridge"]);
        await Assert.That(taken.HasError<PantryNameTaken>()).IsTrue();
        await Assert
            .That(moved.Value.Locations.Select(l => l.Name))
            .IsEquivalentTo(["Fridge", "Deep freeze"]);
        await Assert.That(removed.Value.Locations.Select(l => l.Name)).IsEquivalentTo(["Fridge"]);
        await Assert
            .That(
                (await App.AddLocation(sam, "Deep freeze")).Value.FindLocation("Deep freeze").Stock
            )
            .IsEmpty();
    }

    [Test]
    public async Task A_stock_is_removed_and_a_name_that_is_blank_or_too_long_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");
        var stocked = await App.Stock(sam, freezer.Id, "green-pea");

        var blank = await App.AddLocation(sam, "  ");
        var tooLong = await App.AddLocation(sam, new string('a', 41));
        var removed = await App.Send<Result<PantryView>>(
            new RemovePantryStock(sam, stocked.Value.FindStock("Freezer", "green-pea").Stock.Id)
        );
        var again = await App.Send<Result<PantryView>>(new RemovePantryStock(sam, Guid.NewGuid()));

        await Assert.That(blank.HasError<PantryNameInvalid>()).IsTrue();
        await Assert.That(tooLong.HasError<PantryNameInvalid>()).IsTrue();
        await Assert.That(removed.Value.FindLocation("Freezer").Stock).IsEmpty();
        await Assert.That(again.HasError<NoSuchPantryStock>()).IsTrue();
    }
}
