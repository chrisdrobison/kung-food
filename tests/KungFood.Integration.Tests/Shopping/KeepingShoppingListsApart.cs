using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class KeepingShoppingListsApart
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_list()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var cake = await App.MakeRecipe(sam, "Cake", CreateLine("2 cups flour", 2, "cup", "flour"));
        var ours = await App.AddRecipe(sam, cake);
        var flour = ours.Value.FindItem("flour");

        var theirList = await App.GetShoppingListAsync(alex);
        var theirAdd = await App.AddRecipe(alex, cake);
        var theirCheck = await App.Check(alex, flour.Item);
        var theirDelete = await App.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(alex, flour.Item.Id)
        );
        var theirRemove = await App.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(alex, cake.Id)
        );
        await App.Send<Result<ShoppingListView>>(new ClearCheckedShoppingItems(alex));
        await App.AddByHand(alex, "oat milk");

        await Assert.That(theirList.Aisles).IsEmpty();
        await Assert.That(theirAdd.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(theirCheck.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That(theirDelete.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That(theirRemove.HasError<RecipeNotOnShoppingList>()).IsTrue();
        var kept = (await App.GetShoppingListAsync(sam)).FindItem("flour");
        await Assert.That(kept.Item.Checked).IsFalse();
        await Assert.That((await App.GetShoppingListAsync(sam)).GetItems().Count).IsEqualTo(1);
        await Assert
            .That((await App.GetShoppingListAsync(alex)).GetFoodIds())
            .IsEquivalentTo(["oat-milk"]);
    }
}
