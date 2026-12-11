using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Testing;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class TellingTheHouseholdTheShoppingListChanged
{
    private static async Task<(
        SpecSystem System,
        SignedUpAccount Sam,
        SignedUpAccount Alex
    )> StartAsync()
    {
        var system = await AccountsAndHouseholds.StartAsync();
        return (
            system,
            await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"),
            await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex")
        );
    }

    private static IReadOnlyList<HouseholdNotice> Sent(SpecSystem system) =>
        system.Fake<InMemoryHouseholdNotices>().Sent;

    [Test]
    public async Task A_list_nobody_used_is_at_version_0_and_reading_it_tells_nobody()
    {
        var (system, sam, _) = await StartAsync();
        await using var _ = system;

        var listed = await Listed(system, sam);

        await Assert.That(listed.Version).IsEqualTo(0);
        await Assert.That(Sent(system)).IsEmpty();
    }

    [Test]
    public async Task Each_change_gives_one_notice_with_the_new_version_and_the_version_rises_by_one()
    {
        var (system, sam, _) = await StartAsync();
        await using var _ = system;
        var pie = await MakeRecipe(system, sam, "Pie", Line("2 lemons", 2, null, "lemon"));

        var byHand = await AddByHand(system, sam, "oat milk");
        var recipe = await AddRecipe(system, sam, pie);
        var checkedOff = await system.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(sam.Caller, ItemFor(recipe.Value, "lemon").Item.Id, true)
        );
        var removed = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam.Caller, pie.Id)
        );
        var deleted = await system.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam.Caller, ItemFor(byHand.Value, "oat-milk").Item.Id)
        );
        var cleared = await system.Send<Result<ShoppingListView>>(
            new ClearCheckedShoppingItems(sam.Caller)
        );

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
            .That(Sent(system))
            .IsEquivalentTo(
                versions.Select(v => new HouseholdNotice(
                    sam.Caller.HouseholdId,
                    LiveEntity.ShoppingList,
                    v
                ))
            );
        await Assert.That((await Listed(system, sam)).Version).IsEqualTo(6);
    }

    [Test]
    public async Task A_refused_command_gives_no_notice_and_keeps_the_version()
    {
        var (system, sam, _) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "oat milk");
        var missing = Guid.NewGuid();
        var pie = await MakeRecipe(system, sam, "Pie");

        var typedNothing = await AddByHand(system, sam, " ");
        var checkedMissing = await system.Send<Result<ShoppingListView>>(
            new SetShoppingItemChecked(sam.Caller, missing, true)
        );
        var deletedMissing = await system.Send<Result<ShoppingListView>>(
            new DeleteShoppingItem(sam.Caller, missing)
        );
        var removedMissing = await system.Send<Result<ShoppingListView>>(
            new RemoveRecipeFromShoppingList(sam.Caller, pie.Id)
        );
        var addedMissing = await AddRecipe(system, sam, pie with { Id = missing });

        await Assert.That(typedNothing.IsFailed).IsTrue();
        await Assert.That(checkedMissing.IsFailed).IsTrue();
        await Assert.That(deletedMissing.IsFailed).IsTrue();
        await Assert.That(removedMissing.IsFailed).IsTrue();
        await Assert.That(addedMissing.IsFailed).IsTrue();
        await Assert.That(Sent(system).Count).IsEqualTo(1);
        await Assert.That((await Listed(system, sam)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_notice_goes_to_the_household_that_changed_and_to_no_other()
    {
        var (system, sam, alex) = await StartAsync();
        await using var _ = system;

        await AddByHand(system, sam, "oat milk");
        await AddByHand(system, alex, "flour");
        await AddByHand(system, alex, "lemon");

        await Assert
            .That(
                Sent(system)
                    .Where(n => n.HouseholdId == sam.Caller.HouseholdId)
                    .Select(n => n.Version)
            )
            .IsEquivalentTo([1L]);
        await Assert
            .That(
                Sent(system)
                    .Where(n => n.HouseholdId == alex.Caller.HouseholdId)
                    .Select(n => n.Version)
            )
            .IsEquivalentTo([1L, 2L]);
        await Assert.That((await Listed(system, sam)).Version).IsEqualTo(1);
    }
}
