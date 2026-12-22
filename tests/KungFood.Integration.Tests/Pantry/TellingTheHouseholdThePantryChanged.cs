using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class TellingTheHouseholdThePantryChanged
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Each_kept_change_gives_one_notice_with_the_new_version_and_reading_gives_none()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.GetPantryAsync(sam);
        var added = await App.AddLocation(sam, "Freezer");
        var freezer = added.Value.FindLocation("Freezer");
        var stocked = await App.Stock(sam, freezer.Id, "green-pea");
        var id = stocked.Value.FindStock("Freezer", "green-pea").Stock.Id;
        var state = await App.Send<Result<PantryView>>(
            new SetPantryStockState(sam, id, StockState.Low)
        );
        var removed = await App.Send<Result<PantryView>>(new RemovePantryStock(sam, id));

        long[] versions =
        [
            added.Value.Version,
            stocked.Value.Version,
            state.Value.Version,
            removed.Value.Version,
        ];

        await Assert.That(versions).IsEquivalentTo([1L, 2L, 3L, 4L]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId))
            .IsEquivalentTo(
                versions.Select(v => new HouseholdNotice(sam.HouseholdId, LiveEntity.Pantry, v))
            );
    }

    [Test]
    public async Task A_refusal_and_a_change_that_changes_nothing_give_no_notice()
    {
        var sam = await App.CreateHouseholdAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");
        var id = (await App.Stock(sam, freezer.Id, "green-pea"))
            .Value.FindStock("Freezer", "green-pea")
            .Stock.Id;

        var refused = await App.AddLocation(sam, "freezer");
        var same = await App.Send<Result<PantryView>>(
            new SetPantryStockState(sam, id, StockState.Have)
        );

        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(same.Value.Version).IsEqualTo(2);
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_notice_goes_to_the_household_that_changed_and_to_no_other()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();

        await App.AddLocation(sam, "Freezer");
        await App.AddLocation(alex, "Fridge");
        await App.AddLocation(alex, "Cupboard");

        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Select(n => n.Version))
            .IsEquivalentTo([1L]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(alex.HouseholdId).Select(n => n.Version))
            .IsEquivalentTo([1L, 2L]);
    }
}
