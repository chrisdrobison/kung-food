using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Foods;
using KungFood.Domain.Shopping;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class CheckingOffTheShoppingList
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static Task<Result<ShoppingListView>> Check(
        SpecSystem system,
        SignedUpAccount who,
        ShoppingItemView item,
        bool isChecked
    ) =>
        system.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(who.Caller, item.Item.Id, isChecked)
        );

    [Test]
    public async Task A_checked_item_stays_checked_when_the_list_is_read_again_and_can_be_unchecked()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var added = await AddByHand(system, sam, "2 lemons");

        var checkedOff = await Check(system, sam, ItemFor(added.Value, "lemon"), true);
        var later = await Listed(system, sam);
        var unchecked_ = await Check(system, sam, ItemFor(later, "lemon"), false);

        await Assert.That(ItemFor(checkedOff.Value, "lemon").Item.Checked).IsTrue();
        await Assert.That(ItemFor(later, "lemon").Item.Checked).IsTrue();
        await Assert.That(ItemFor(unchecked_.Value, "lemon").Item.Checked).IsFalse();
    }

    [Test]
    public async Task Clearing_checked_removes_checked_items_and_keeps_the_rest()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "2 lemons");
        var added = await AddByHand(system, sam, "oat milk");
        await Check(system, sam, ItemFor(added.Value, "lemon"), true);

        var cleared = await system.Send<Result<ShoppingListView>>(
            new ClearCheckedShoppingItems(sam.Caller)
        );

        await Assert.That(FoodIds(cleared.Value)).IsEquivalentTo(["oat-milk"]);
        await Assert.That(Items(await Listed(system, sam)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_item_is_deleted_with_all_its_contributions()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var pie = await MakeRecipe(system, sam, "Pie", Line("2 lemons", 2, null, "lemon"));
        await AddRecipe(system, sam, pie);
        var added = await AddByHand(system, sam, "3 lemons");

        var deleted = await system.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam.Caller, ItemFor(added.Value, "lemon").Item.Id)
        );

        await Assert.That(deleted.Value.Aisles).IsEmpty();
    }

    [Test]
    public async Task An_item_that_is_not_on_the_list_is_refused_everywhere()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var missing = Guid.NewGuid();

        var checkedOff = await system.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(sam.Caller, missing, true)
        );
        var deleted = await system.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam.Caller, missing)
        );

        await Assert.That(checkedOff.HasError<NoSuchShoppingItem>()).IsTrue();
        await Assert.That(deleted.HasError<NoSuchShoppingItem>()).IsTrue();
    }

    [Test]
    public async Task Items_are_grouped_by_the_catalogues_aisles_in_its_order_with_unknown_items_last()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "unicorn glitter");
        await AddByHand(system, sam, "oat milk");
        await AddByHand(system, sam, "flour");
        await AddByHand(system, sam, "2 lemons");
        var listed = await AddByHand(system, sam, "milk");

        await Assert
            .That(AisleNames(listed.Value))
            .IsEquivalentTo(
                ["Produce", "DairyAndEggs", "BakingAndSweeteners", "Beverages", "none"],
                CollectionOrdering.Matching
            );
        await Assert.That(listed.Value.Aisles[0].Aisle).IsEqualTo(FoodAisle.Produce);
        await Assert.That(listed.Value.Aisles[^1].Aisle).IsNull();
    }

    [Test]
    public async Task Within_an_aisle_unchecked_items_come_first_then_checked_ones_each_by_name()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "lime");
        await AddByHand(system, sam, "banana");
        await AddByHand(system, sam, "apple");
        var listed = await AddByHand(system, sam, "lemon");
        await Check(system, sam, ItemFor(listed.Value, "apple"), true);
        var checkedOff = await Check(system, sam, ItemFor(listed.Value, "lemon"), true);

        await Assert
            .That(Items(checkedOff.Value).Select(i => i.Item.Text))
            .IsEquivalentTo(["Banana", "Lime", "Apple", "Lemon"], CollectionOrdering.Matching);
    }
}
