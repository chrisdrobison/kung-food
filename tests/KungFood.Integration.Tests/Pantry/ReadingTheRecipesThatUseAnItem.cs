using FluentResults;
using KungFood.Application.Pantry;
using KungFood.Domain.Pantry;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Pantry.PantryScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Pantry;

public class ReadingTheRecipesThatUseAnItem
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task The_households_recipes_with_the_food_are_read_and_no_other_households()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await App.CreateRecipeAsync(sam, "Leek and carrot soup", "2 leeks", "1 carrot");
        await App.CreateRecipeAsync(sam, "Leek rice", "1 cup rice", "1 leek");
        await App.CreateRecipeAsync(sam, "Rice", "1 cup rice");
        await App.CreateRecipeAsync(alex, "Their leeks", "1 leek");
        var shelf = (await App.AddLocation(sam, "Shelf")).Value.FindLocation("Shelf");
        await App.Stock(sam, shelf.Id, "rice");
        var leek = (await App.Stock(sam, shelf.Id, "leek")).Value.FindStock("Shelf", "leek");

        var found = await ReadRecipesAsync(sam, leek.Stock.Id);

        await Assert
            .That(found.Value.Select(r => r.Listing.Title))
            .IsEquivalentTo(["Leek rice", "Leek and carrot soup"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Another_households_item_and_an_unknown_one_are_no_such_stock()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var shelf = (await App.AddLocation(alex, "Shelf")).Value.FindLocation("Shelf");
        var theirs = (await App.Stock(alex, shelf.Id, "leek")).Value.FindStock("Shelf", "leek");

        var other = await ReadRecipesAsync(sam, theirs.Stock.Id);
        var unknown = await ReadRecipesAsync(sam, Guid.NewGuid());

        await Assert.That(other.HasError<NoSuchPantryStock>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchPantryStock>()).IsTrue();
    }

    private Task<Result<IReadOnlyList<PantryStockRecipe>>> ReadRecipesAsync(
        KungFood.Domain.Households.Caller who,
        Guid stockId
    ) =>
        App.Send<Result<IReadOnlyList<PantryStockRecipe>>>(
            new ListRecipesUsingPantryStock(who, stockId)
        );
}
