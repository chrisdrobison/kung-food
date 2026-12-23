using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class KeepingPantriesApart
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_pantry()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");
        var peas = (await App.Stock(sam, freezer.Id, "green-pea"))
            .Value.FindStock("Freezer", "green-pea")
            .Stock;

        var theirPantry = await App.GetPantryAsync(alex);
        var theirStock = await App.Stock(alex, freezer.Id, "green-pea");
        var theirRename = await App.Send<Result<PantryView>>(
            new RenamePantryLocation(alex, freezer.Id, "Mine")
        );
        var theirRemove = await App.Send<Result<PantryView>>(
            new RemovePantryLocation(alex, freezer.Id)
        );
        var theirOrder = await App.Send<Result<PantryView>>(
            new ReorderPantryLocations(alex, [freezer.Id])
        );
        var theirState = await App.Send<Result<PantryView>>(
            new SetPantryStockState(alex, peas.Id, StockState.Out)
        );
        var theirMove = await App.Send<Result<PantryView>>(
            new MovePantryStock(alex, peas.Id, freezer.Id)
        );
        var own = (
            await App.Send<Result<PantryView>>(
                new StockPantryFood(
                    sam,
                    freezer.Id,
                    null,
                    StockState.Have,
                    null,
                    null,
                    null,
                    "Peas mix"
                )
            )
        )
            .Value.FindLocation("Freezer")
            .Stock.Single(s => s.Stock.OwnName is not null)
            .Stock;
        var theirLink = await App.Send<Result<PantryView>>(
            new LinkPantryStock(alex, own.Id, "rice")
        );
        var theirDelete = await App.Send<Result<PantryView>>(new RemovePantryStock(alex, peas.Id));
        await App.AddLocation(alex, "Freezer");

        await Assert.That(theirPantry.Locations).IsEmpty();
        await Assert.That(theirStock.HasError<NoSuchPantryLocation>()).IsTrue();
        await Assert.That(theirRename.HasError<NoSuchPantryLocation>()).IsTrue();
        await Assert.That(theirRemove.HasError<NoSuchPantryLocation>()).IsTrue();
        await Assert.That(theirOrder.HasError<PantryOrderInvalid>()).IsTrue();
        await Assert.That(theirState.HasError<NoSuchPantryStock>()).IsTrue();
        await Assert.That(theirMove.HasError<NoSuchPantryStock>()).IsTrue();
        await Assert.That(theirDelete.HasError<NoSuchPantryStock>()).IsTrue();
        await Assert.That(theirLink.HasError<NoSuchPantryStock>()).IsTrue();
        var ours = (await App.GetPantryAsync(sam)).FindStock("Freezer", "green-pea");
        await Assert.That(ours.Stock.State).IsEqualTo(StockState.Have);
        await Assert.That((await App.GetPantryAsync(alex)).FindLocation("Freezer").Stock).IsEmpty();
    }
}
