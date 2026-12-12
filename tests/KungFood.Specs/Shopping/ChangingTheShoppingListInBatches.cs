using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Live;
using KungFood.Domain.Shopping;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Specs.Imports;
using KungFood.Testing;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Shopping;

public class ChangingTheShoppingListInBatches
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static ShoppingChange Add(string? text) => new(ShoppingChangeKind.Add, Text: text);

    private static ShoppingChange Check(string id) => new(ShoppingChangeKind.Check, ItemId: id);

    private static ShoppingChange Uncheck(string id) => new(ShoppingChangeKind.Uncheck, ItemId: id);

    private static ShoppingChange Remove(string id) => new(ShoppingChangeKind.Remove, ItemId: id);

    private static Task<Result<ShoppingListUpdate>> Update(
        SpecSystem system,
        SignedUpAccount who,
        bool confirm,
        params ShoppingChange[] changes
    ) =>
        system.Send<Result<ShoppingListUpdate>>(
            new UpdateShoppingList(who.Caller, changes, confirm)
        );

    private static IReadOnlyList<HouseholdNotice> Sent(SpecSystem system) =>
        system.Fake<InMemoryHouseholdNotices>().Sent;

    [Test]
    public async Task Entries_are_added_as_a_member_would_type_them_with_catalogue_matching_and_the_answer_says_what_each_became()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var updated = await Update(
            system,
            sam,
            false,
            Add("2 litres oat milk"),
            Add("unicorn glitter")
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(updated.Value.Applied).IsTrue();
        await Assert
            .That(updated.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [ShoppingChangeStatus.Added, ShoppingChangeStatus.Added],
                CollectionOrdering.Matching
            );
        await Assert.That(updated.Value.Outcomes[0].Item!.FoodId).IsEqualTo("oat-milk");
        await Assert.That(updated.Value.Outcomes[1].Item!.Text).IsEqualTo("unicorn glitter");
        await Assert.That(Items(updated.Value.List).Count).IsEqualTo(2);
        await Assert.That(FoodIds(await Listed(system, sam))).IsEquivalentTo(["none", "oat-milk"]);
    }

    [Test]
    public async Task An_entry_of_a_food_already_on_the_list_joins_that_item_and_says_so()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "oat milk");
        var existing = Items(await Listed(system, sam)).Single().Item;

        var updated = await Update(system, sam, false, Add("1 cup oat milk"));

        var outcome = updated.Value.Outcomes.Single();
        await Assert.That(outcome.Status).IsEqualTo(ShoppingChangeStatus.AddedToExisting);
        await Assert.That(outcome.Item!.Id).IsEqualTo(existing.Id);
        await Assert.That(Items(await Listed(system, sam)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Entries_are_applied_in_order()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "oat milk");
        var id = Items(await Listed(system, sam)).Single().Item.Id.ToString();

        await Update(system, sam, false, Check(id), Uncheck(id));
        var afterUncheck = Items(await Listed(system, sam)).Single().Item.Checked;
        var second = await Update(system, sam, false, Uncheck(id), Check(id));

        await Assert.That(afterUncheck).IsFalse();
        await Assert.That(Items(await Listed(system, sam)).Single().Item.Checked).IsTrue();
        await Assert
            .That(second.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [ShoppingChangeStatus.Unchecked, ShoppingChangeStatus.Checked],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task One_entry_that_fails_does_not_stop_the_others_and_each_says_why()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "oat milk");
        var id = Items(await Listed(system, sam)).Single().Item.Id.ToString();

        var updated = await Update(
            system,
            sam,
            false,
            Add("  "),
            Check(Guid.NewGuid().ToString()),
            Add("unicorn glitter"),
            Check("not-an-id"),
            Add(new string('x', 1001)),
            Check(id)
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert
            .That(updated.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [
                    ShoppingChangeStatus.TextMissing,
                    ShoppingChangeStatus.NoSuchItem,
                    ShoppingChangeStatus.Added,
                    ShoppingChangeStatus.ItemIdInvalid,
                    ShoppingChangeStatus.TextTooLong,
                    ShoppingChangeStatus.Checked,
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(Items(await Listed(system, sam)).Count).IsEqualTo(2);
        await Assert.That(Items(await Listed(system, sam)).Count(i => i.Item.Checked)).IsEqualTo(1);
    }

    [Test]
    public async Task Fifty_entries_are_allowed_and_fifty_one_or_none_are_refused_with_nothing_changed()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var fifty = await Update(
            system,
            sam,
            false,
            [.. Enumerable.Range(0, 50).Select(i => Add($"thing {i}"))]
        );
        var fiftyOne = await Update(
            system,
            sam,
            false,
            [.. Enumerable.Range(0, 51).Select(i => Add($"other {i}"))]
        );
        var none = await Update(system, sam, false);

        await Assert.That(fifty.IsSuccess).IsTrue();
        await Assert.That(fiftyOne.HasError<ShoppingBatchSizeInvalid>()).IsTrue();
        await Assert.That(none.HasError<ShoppingBatchSizeInvalid>()).IsTrue();
        await Assert.That(Items(await Listed(system, sam)).Count).IsEqualTo(50);
    }

    [Test]
    public async Task A_batch_is_one_change_with_one_notice_and_a_batch_that_changes_nothing_gives_none()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var updated = await Update(
            system,
            sam,
            false,
            Add("oat milk"),
            Add("unicorn glitter"),
            Add("lemons")
        );
        var nothing = await Update(system, sam, false, Add(" "), Check(Guid.NewGuid().ToString()));

        await Assert.That(updated.Value.List.Version).IsEqualTo(1);
        await Assert.That(nothing.Value.Applied).IsTrue();
        await Assert.That(nothing.Value.List.Version).IsEqualTo(1);
        await Assert
            .That(Sent(system))
            .IsEquivalentTo([
                new HouseholdNotice(sam.Caller.HouseholdId, LiveEntity.ShoppingList, 1),
            ]);
    }

    [Test]
    public async Task Removing_without_confirmation_changes_nothing_at_all_and_names_what_it_would_remove()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "oat milk");
        var id = Items(await Listed(system, sam)).Single().Item.Id.ToString();
        var notices = Sent(system).Count;

        var updated = await Update(system, sam, false, Add("unicorn glitter"), Remove(id));

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(updated.Value.Applied).IsFalse();
        await Assert.That(updated.Value.Outcomes).IsEmpty();
        await Assert
            .That(updated.Value.WouldRemove.Select(i => i.Text))
            .IsEquivalentTo(["Oat milk"]);
        await Assert.That(FoodIds(await Listed(system, sam))).IsEquivalentTo(["oat-milk"]);
        await Assert.That(Sent(system).Count).IsEqualTo(notices);
    }

    [Test]
    public async Task Removing_with_confirmation_takes_the_item_off_with_the_rest_of_the_batch()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await AddByHand(system, sam, "oat milk");
        var id = Items(await Listed(system, sam)).Single().Item.Id.ToString();

        var updated = await Update(
            system,
            sam,
            true,
            Add("unicorn glitter"),
            Remove(id),
            Remove(id)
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
        await Assert.That(updated.Value.Outcomes[1].Item!.Text).IsEqualTo("Oat milk");
        await Assert.That(FoodIds(await Listed(system, sam))).IsEquivalentTo(["none"]);
    }

    [Test]
    public async Task Another_households_item_cannot_be_checked_or_removed()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await AddByHand(system, alex, "oat milk");
        var theirs = Items(await Listed(system, alex)).Single().Item.Id.ToString();

        var updated = await Update(system, sam, true, Check(theirs), Remove(theirs));

        await Assert
            .That(updated.Value.Outcomes.Select(o => o.Status))
            .IsEquivalentTo(
                [ShoppingChangeStatus.NoSuchItem, ShoppingChangeStatus.NoSuchItem],
                CollectionOrdering.Matching
            );
        await Assert.That(Items(await Listed(system, alex)).Count).IsEqualTo(1);
        await Assert.That(Items(await Listed(system, alex)).Single().Item.Checked).IsFalse();
    }
}
