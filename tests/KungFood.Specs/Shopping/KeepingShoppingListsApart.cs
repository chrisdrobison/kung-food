using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class KeepingShoppingListsApart
{
    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_list()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var cake = await MakeRecipe(system, sam, "Cake", Line("2 cups flour", 2, "cup", "flour"));
        var ours = await AddRecipe(system, sam, cake);
        var flour = ItemFor(ours.Value, "flour");

        var theirList = await Listed(system, alex);
        var theirAdd = await AddRecipe(system, alex, cake);
        var theirCheck = await system.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(alex.Caller, flour.Item.Id, true)
        );
        var theirDelete = await system.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(alex.Caller, flour.Item.Id)
        );
        var theirRemove = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(alex.Caller, cake.Id)
        );
        await system.Send<Result<ShoppingListView>>(new ClearCheckedShoppingItems(alex.Caller));
        await AddByHand(system, alex, "oat milk");

        await Assert.That(theirList.Aisles).IsEmpty();
        await Assert.That(theirAdd.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(theirCheck.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That(theirDelete.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That(theirRemove.HasError<RecipeNotOnShoppingList>()).IsTrue();
        var kept = ItemFor(await Listed(system, sam), "flour");
        await Assert.That(kept.Item.Checked).IsFalse();
        await Assert.That(Items(await Listed(system, sam)).Count).IsEqualTo(1);
        await Assert.That(FoodIds(await Listed(system, alex))).IsEquivalentTo(["oat-milk"]);
    }
}
