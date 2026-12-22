using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class CheckingOffTheShoppingList
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_checked_item_stays_checked_when_the_list_is_read_again_and_can_be_unchecked()
    {
        var sam = await App.CreateHouseholdAsync();
        var added = await App.AddByHand(sam, "2 lemons");

        var checkedOff = await App.Check(sam, added.Value.FindItem("lemon").Item);
        var later = await App.GetShoppingListAsync(sam);
        var unchecked_ = await App.Check(sam, later.FindItem("lemon").Item, false);

        await Assert.That(checkedOff.Value.FindItem("lemon").Item.Checked).IsTrue();
        await Assert.That(later.FindItem("lemon").Item.Checked).IsTrue();
        await Assert.That(unchecked_.Value.FindItem("lemon").Item.Checked).IsFalse();
        await Assert
            .That((await App.GetShoppingListAsync(sam)).FindItem("lemon").Item.Checked)
            .IsFalse();
    }

    [Test]
    public async Task Clearing_checked_removes_checked_items_and_keeps_the_rest()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddByHand(sam, "2 lemons");
        var added = await App.AddByHand(sam, "oat milk");
        await App.Check(sam, added.Value.FindItem("lemon").Item);

        var cleared = await App.Send<Result<ShoppingListView>>(new ClearCheckedShoppingItems(sam));

        await Assert.That(cleared.Value.GetFoodIds()).IsEquivalentTo(["oat-milk"]);
        await Assert.That((await App.GetShoppingListAsync(sam)).GetItems().Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_item_is_deleted_with_all_its_contributions()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = await App.MakeRecipe(sam, "Pie", CreateLine("2 lemons", 2, null, "lemon"));
        await App.AddRecipe(sam, pie);
        var added = await App.AddByHand(sam, "3 lemons");

        var deleted = await App.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam, added.Value.FindItem("lemon").Item.Id)
        );

        await Assert.That(deleted.Value.Aisles).IsEmpty();
        await Assert.That((await App.GetShoppingListAsync(sam)).Aisles).IsEmpty();
    }

    [Test]
    public async Task An_item_that_is_not_on_the_list_is_refused_everywhere()
    {
        var sam = await App.CreateHouseholdAsync();
        var missing = Guid.NewGuid();

        var checkedOff = await App.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(sam, missing, true)
        );
        var deleted = await App.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam, missing)
        );

        await Assert.That(checkedOff.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That(deleted.HasError<NoSuchShoppingItem>()).IsTrue();
    }
}
