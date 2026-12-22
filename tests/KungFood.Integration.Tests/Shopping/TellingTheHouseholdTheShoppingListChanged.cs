using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class TellingTheHouseholdTheShoppingListChanged
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_list_nobody_used_is_empty_at_version_0_and_reading_it_tells_nobody()
    {
        var sam = await App.CreateHouseholdAsync();

        var listed = await App.GetShoppingListAsync(sam);

        await Assert.That(listed.Aisles).IsEmpty();
        await Assert.That(listed.Version).IsEqualTo(0);
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId)).IsEmpty();
    }

    [Test]
    public async Task Each_change_gives_one_notice_with_the_new_version_and_the_version_rises_by_one()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = await App.MakeRecipe(sam, "Pie", CreateLine("2 lemons", 2, null, "lemon"));

        var byHand = await App.AddByHand(sam, "oat milk");
        var recipe = await App.AddRecipe(sam, pie);
        var checkedOff = await App.Check(sam, recipe.Value.FindItem("lemon").Item);
        var removed = await App.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam, pie.Id)
        );
        var deleted = await App.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam, byHand.Value.FindItem("oat-milk").Item.Id)
        );
        var cleared = await App.Send<Result<ShoppingListView>>(new ClearCheckedShoppingItems(sam));

        long[] versions =
        [
            byHand.Value.Version,
            recipe.Value.Version,
            checkedOff.Value.Version,
            removed.Value.Version,
            deleted.Value.Version,
            cleared.Value.Version,
        ];
        await Assert.That(versions).IsEquivalentTo([1L, 2L, 3L, 4L, 5L, 6L]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId))
            .IsEquivalentTo(
                versions.Select(v => new HouseholdNotice(
                    sam.HouseholdId,
                    LiveEntity.ShoppingList,
                    v
                ))
            );
        await Assert.That((await App.GetShoppingListAsync(sam)).Version).IsEqualTo(6);
    }

    [Test]
    public async Task A_refused_command_gives_no_notice_and_keeps_the_version()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddByHand(sam, "oat milk");
        var missing = Guid.NewGuid();
        var pie = await App.MakeRecipe(sam, "Pie");

        var typedNothing = await App.AddByHand(sam, " ");
        var checkedMissing = await App.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(sam, missing, true)
        );
        var deletedMissing = await App.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam, missing)
        );
        var removedMissing = await App.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam, pie.Id)
        );
        var addedMissing = await App.Send<Result<ShoppingListView>>(
            new AddRecipeToShoppingList(sam, missing, null, null, [])
        );

        await Assert.That(typedNothing.IsFailed).IsTrue();
        await Assert.That(checkedMissing.IsFailed).IsTrue();
        await Assert.That(deletedMissing.IsFailed).IsTrue();
        await Assert.That(removedMissing.IsFailed).IsTrue();
        await Assert.That(addedMissing.IsFailed).IsTrue();
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count).IsEqualTo(1);
        await Assert.That((await App.GetShoppingListAsync(sam)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_notice_goes_to_the_household_that_changed_and_to_no_other()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();

        await App.AddByHand(sam, "oat milk");
        await App.AddByHand(alex, "flour");
        await App.AddByHand(alex, "lemon");

        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Select(n => n.Version))
            .IsEquivalentTo([1L]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(alex.HouseholdId).Select(n => n.Version))
            .IsEquivalentTo([1L, 2L]);
        await Assert.That((await App.GetShoppingListAsync(sam)).Version).IsEqualTo(1);
    }
}
