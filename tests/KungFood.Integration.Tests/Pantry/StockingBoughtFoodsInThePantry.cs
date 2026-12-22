using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class StockingBoughtFoodsInThePantry
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<PantryView>> StockFoods(
        Domain.Households.Caller who,
        params PantryPlacement[] entries
    ) => App.Send<Result<PantryView>>(new MarkPantryFoodsOnHand(who, entries));

    [Test]
    public async Task Green_peas_out_in_the_Freezer_become_have_and_rice_is_added_to_the_Cupboard_in_one_step()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddLocation(sam, "Freezer");
        var made = (await App.AddLocation(sam, "Cupboard")).Value;
        var freezer = made.FindLocation("Freezer");
        var cupboard = made.FindLocation("Cupboard");
        var peas = await App.Stock(sam, freezer.Id, "green-pea", StockState.Out);
        var before = peas.Value.Version;

        var result = await StockFoods(
            sam,
            new PantryPlacement(freezer.Id, "green-pea"),
            new PantryPlacement(cupboard.Id, "rice")
        );

        var pantry = await App.GetPantryAsync(sam);
        await Assert.That(result.Value.Version).IsEqualTo(before + 1);
        await Assert
            .That(pantry.FindStock("Freezer", "green-pea").Stock.State)
            .IsEqualTo(StockState.Have);
        await Assert
            .That(pantry.FindStock("Cupboard", "rice").Stock.State)
            .IsEqualTo(StockState.Have);
    }

    [Test]
    public async Task An_exact_amount_on_the_stock_is_left_and_one_notice_is_sent_only_when_something_changed()
    {
        var sam = await App.CreateHouseholdAsync();
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.FindLocation("Cupboard");
        var stocked = await App.Stock(
            sam,
            cupboard.Id,
            "flour",
            StockState.Low,
            numerator: 3,
            denominator: 2,
            unit: "kg"
        );
        var sent = App.Notices.GetNoticesSentTo(sam.HouseholdId).Count;

        var changed = await StockFoods(sam, new PantryPlacement(cupboard.Id, "flour"));
        var again = await StockFoods(sam, new PantryPlacement(cupboard.Id, "flour"));

        var flour = (await App.GetPantryAsync(sam)).FindStock("Cupboard", "flour").Stock;
        await Assert.That(flour.State).IsEqualTo(StockState.Have);
        await Assert
            .That(flour.Amount)
            .IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Kilogram));
        await Assert.That(changed.Value.Version).IsEqualTo(stocked.Value.Version + 1);
        await Assert.That(again.Value.Version).IsEqualTo(changed.Value.Version);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Skip(sent))
            .IsEquivalentTo([
                new HouseholdNotice(sam.HouseholdId, LiveEntity.Pantry, changed.Value.Version),
            ]);
    }

    [Test]
    public async Task One_refused_entry_changes_nothing_for_the_others()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");
        var theirs = (await App.AddLocation(alex, "Cupboard")).Value.FindLocation("Cupboard");

        var foreign = await StockFoods(
            sam,
            new PantryPlacement(freezer.Id, "rice"),
            new PantryPlacement(theirs.Id, "rice")
        );
        var unknown = await StockFoods(
            sam,
            new PantryPlacement(freezer.Id, "rice"),
            new PantryPlacement(freezer.Id, "unobtainium")
        );
        var noFood = await StockFoods(sam, new PantryPlacement(freezer.Id, null!));
        var none = await StockFoods(sam);
        var twice = await StockFoods(
            sam,
            new PantryPlacement(freezer.Id, "rice"),
            new PantryPlacement(freezer.Id, "rice")
        );

        await Assert.That(foreign.HasError<NoSuchPantryLocation>()).IsTrue();
        await Assert.That(unknown.HasError<PantryFoodUnknown>()).IsTrue();
        await Assert.That(noFood.HasError<PantryItemNameInvalid>()).IsTrue();
        await Assert.That(none.HasError<PantryEntriesInvalid>()).IsTrue();
        await Assert.That(twice.HasError<PantryEntriesInvalid>()).IsTrue();
        await Assert.That((await App.GetPantryAsync(sam)).FindLocation("Freezer").Stock).IsEmpty();
        await Assert
            .That((await App.GetPantryAsync(alex)).FindLocation("Cupboard").Stock)
            .IsEmpty();
    }
}
