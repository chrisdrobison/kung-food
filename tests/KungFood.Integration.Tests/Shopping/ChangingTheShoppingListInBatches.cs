using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Shopping;

public class ChangingTheShoppingListInBatches
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ShoppingChange CreateAddChange(string? text) =>
        new(ShoppingChangeKind.Add, Text: text);

    private static ShoppingChange CreateCheckChange(string id) =>
        new(ShoppingChangeKind.Check, ItemId: id);

    private static ShoppingChange CreateRemoveChange(string id) =>
        new(ShoppingChangeKind.Remove, ItemId: id);

    private Task<Result<ShoppingListUpdate>> Update(
        Caller who,
        bool confirm,
        params ShoppingChange[] changes
    ) => App.Send<Result<ShoppingListUpdate>>(new UpdateShoppingList(who, changes, confirm));

    [Test]
    public async Task Fifty_entries_are_allowed_and_fifty_one_or_none_are_refused_with_nothing_changed()
    {
        var sam = await App.CreateHouseholdAsync();

        var fifty = await Update(
            sam,
            false,
            [.. Enumerable.Range(0, 50).Select(i => CreateAddChange($"thing {i}"))]
        );
        var fiftyOne = await Update(
            sam,
            false,
            [.. Enumerable.Range(0, 51).Select(i => CreateAddChange($"other {i}"))]
        );
        var none = await Update(sam, false);

        await Assert.That(fifty.IsSuccess).IsTrue();
        await Assert.That(fiftyOne.HasError<ShoppingBatchSizeInvalid>()).IsTrue();
        await Assert.That(none.HasError<ShoppingBatchSizeInvalid>()).IsTrue();
        await Assert.That((await App.GetShoppingListAsync(sam)).GetItems().Count).IsEqualTo(50);
    }

    [Test]
    public async Task A_batch_is_one_change_with_one_notice_and_a_batch_that_changes_nothing_gives_none()
    {
        var sam = await App.CreateHouseholdAsync();

        var updated = await Update(
            sam,
            false,
            CreateAddChange("oat milk"),
            CreateAddChange("unicorn glitter"),
            CreateAddChange("lemons")
        );
        var nothing = await Update(
            sam,
            false,
            CreateAddChange(" "),
            CreateCheckChange(Guid.NewGuid().ToString())
        );

        await Assert.That(updated.Value.Applied).IsTrue();
        await Assert.That(updated.Value.List.Version).IsEqualTo(1);
        await Assert.That(nothing.Value.Applied).IsTrue();
        await Assert.That(nothing.Value.List.Version).IsEqualTo(1);
        await Assert
            .That((await App.GetShoppingListAsync(sam)).GetFoodIds())
            .IsEquivalentTo(["lemon", "none", "oat-milk"]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId))
            .IsEquivalentTo([new HouseholdNotice(sam.HouseholdId, LiveEntity.ShoppingList, 1)]);
    }

    [Test]
    public async Task Removing_without_confirmation_changes_nothing_at_all_and_names_what_it_would_remove()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddByHand(sam, "oat milk");
        var id = (await App.GetShoppingListAsync(sam)).GetItems().Single().Item.Id.ToString();

        var updated = await Update(
            sam,
            false,
            CreateAddChange("unicorn glitter"),
            CreateRemoveChange(id)
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(updated.Value.Applied).IsFalse();
        await Assert.That(updated.Value.Outcomes).IsEmpty();
        await Assert
            .That(updated.Value.WouldRemove.Select(i => i.Text))
            .IsEquivalentTo(["Oat milk"]);
        await Assert
            .That((await App.GetShoppingListAsync(sam)).GetFoodIds())
            .IsEquivalentTo(["oat-milk"]);
        await Assert.That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Removing_with_confirmation_takes_the_item_off_with_the_rest_of_the_batch()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.AddByHand(sam, "oat milk");
        var id = (await App.GetShoppingListAsync(sam)).GetItems().Single().Item.Id.ToString();

        var updated = await Update(
            sam,
            true,
            CreateAddChange("unicorn glitter"),
            CreateRemoveChange(id),
            CreateRemoveChange(id)
        );

        await Assert
            .That(updated.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [
                    ShoppingChangeStatus.Added,
                    ShoppingChangeStatus.Removed,
                    ShoppingChangeStatus.NoSuchItem,
                ],
                CollectionOrdering.Matching
            );
        await Assert
            .That((await App.GetShoppingListAsync(sam)).GetFoodIds())
            .IsEquivalentTo(["none"]);
    }

    [Test]
    public async Task Another_households_item_cannot_be_checked_or_removed()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await App.AddByHand(alex, "oat milk");
        var theirs = (await App.GetShoppingListAsync(alex)).GetItems().Single().Item.Id.ToString();

        var updated = await Update(
            sam,
            true,
            CreateCheckChange(theirs),
            CreateRemoveChange(theirs)
        );

        await Assert
            .That(updated.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [ShoppingChangeStatus.NoSuchItem, ShoppingChangeStatus.NoSuchItem],
                CollectionOrdering.Matching
            );
        await Assert.That((await App.GetShoppingListAsync(alex)).GetItems().Count).IsEqualTo(1);
        await Assert
            .That((await App.GetShoppingListAsync(alex)).GetItems().Single().Item.Checked)
            .IsFalse();
    }
}
