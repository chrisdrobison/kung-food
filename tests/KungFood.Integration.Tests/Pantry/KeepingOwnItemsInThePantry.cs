using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class KeepingOwnItemsInThePantry
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<PantryView>> StockByName(
        Domain.Households.Caller who,
        Guid location,
        string name
    ) =>
        App.Send<Result<PantryView>>(
            new StockPantryFood(who, location, null, StockState.Have, null, null, null, name)
        );

    [Test]
    public async Task An_own_item_is_stored_under_its_words_and_linked_to_a_food()
    {
        var (sam, _) = await App.CreateTwoHouseholdsAsync();
        var freezer = (await App.AddLocation(sam, "Freezer")).Value.FindLocation("Freezer");

        await StockByName(sam, freezer.Id, "Frozen  peas mix");
        await StockByName(sam, freezer.Id, "Dog food");
        var again = await StockByName(sam, freezer.Id, "dog foods");
        var stored = (await App.GetPantryAsync(sam)).FindLocation("Freezer").Stock;
        var mix = stored.Single(s => s.Stock.OwnName == "Frozen peas mix").Stock;
        await App.Send<Result<PantryView>>(new LinkPantryStock(sam, mix.Id, "green-pea"));

        await Assert.That(again.HasError<PantryFoodAlreadyStocked>()).IsTrue();
        await Assert.That(stored.Select(s => s.Stock.FoodId).OfType<string>()).IsEmpty();
        var linked = (await App.GetPantryAsync(sam)).FindStock("Freezer", "green-pea").Stock;
        await Assert.That(linked.Id).IsEqualTo(mix.Id);
        await Assert.That(linked.OwnName).IsNull();
    }
}
