using KungFood.Domain.Shopping;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Shopping.ShoppingExamples;

namespace KungFood.Specs.Rules.Shopping;

public class ShoppingBatches
{
    private const string NoItem = "00000000-0000-0000-0000-000000000000";

    private static ShoppingChange Add(string? text) => new(ShoppingChangeKind.Add, Text: text);

    private static ShoppingChange Check(string id) => new(ShoppingChangeKind.Check, ItemId: id);

    private static ShoppingChange Uncheck(string id) => new(ShoppingChangeKind.Uncheck, ItemId: id);

    private static ShoppingChange Remove(string id) => new(ShoppingChangeKind.Remove, ItemId: id);

    private static (ShoppingList List, IReadOnlyList<ShoppingChangeOutcome> Outcomes) Apply(
        ShoppingList list,
        params ShoppingChange[] changes
    ) => ShoppingBatch.Apply(list, changes, Catalogue, Noon);

    private static ShoppingChangeStatus[] GetStatuses(
        IReadOnlyList<ShoppingChangeOutcome> outcomes
    ) => [.. outcomes.Select(o => o.Status)];

    [Test]
    public async Task Entries_are_added_as_a_member_would_type_them_and_each_outcome_says_what_it_became()
    {
        var (list, outcomes) = Apply(
            ShoppingList.Empty,
            Add("2 litres oat milk"),
            Add("unicorn glitter")
        );

        await Assert
            .That(GetStatuses(outcomes))
            .IsEquivalentTo(
                [ShoppingChangeStatus.Added, ShoppingChangeStatus.Added],
                CollectionOrdering.Matching
            );
        await Assert.That(outcomes[0].Item!.FoodId).IsEqualTo("oat-milk");
        await Assert.That(outcomes[1].Item!.Text).IsEqualTo("unicorn glitter");
        await Assert.That(GetFoodIds(list)).IsEquivalentTo(["none", "oat-milk"]);
    }

    [Test]
    public async Task An_entry_of_a_food_already_on_the_list_joins_that_item_and_says_so()
    {
        var existing = CreateListFromTyped("oat milk");

        var (list, outcomes) = Apply(existing, Add("1 cup oat milk"));

        var outcome = outcomes.Single();
        await Assert.That(outcome.Status).IsEqualTo(ShoppingChangeStatus.AddedToExisting);
        await Assert.That(outcome.Item!.Id).IsEqualTo(existing.Items.Single().Id);
        await Assert.That(list.Items.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Entries_are_applied_in_order()
    {
        var existing = CreateListFromTyped("oat milk");
        var id = existing.Items.Single().Id.ToString();

        var (afterUncheck, _) = Apply(existing, Check(id), Uncheck(id));
        var (afterCheck, outcomes) = Apply(existing, Uncheck(id), Check(id));

        await Assert.That(afterUncheck.Items.Single().Checked).IsFalse();
        await Assert.That(afterCheck.Items.Single().Checked).IsTrue();
        await Assert
            .That(GetStatuses(outcomes))
            .IsEquivalentTo(
                [ShoppingChangeStatus.Unchecked, ShoppingChangeStatus.Checked],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task One_entry_that_fails_does_not_stop_the_others_and_each_says_why()
    {
        var existing = CreateListFromTyped("oat milk");
        var id = existing.Items.Single().Id.ToString();

        var (list, outcomes) = Apply(
            existing,
            Add("  "),
            Check(Guid.NewGuid().ToString()),
            Add("unicorn glitter"),
            Check("not-an-id"),
            Check(NoItem),
            Add(new string('x', ShoppingListRules.TextMaxLength + 1)),
            Check(id)
        );

        await Assert
            .That(GetStatuses(outcomes))
            .IsEquivalentTo(
                [
                    ShoppingChangeStatus.TextMissing,
                    ShoppingChangeStatus.NoSuchItem,
                    ShoppingChangeStatus.Added,
                    ShoppingChangeStatus.ItemIdInvalid,
                    ShoppingChangeStatus.ItemIdInvalid,
                    ShoppingChangeStatus.TextTooLong,
                    ShoppingChangeStatus.Checked,
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(list.Items.Count).IsEqualTo(2);
        await Assert.That(list.Items.Count(i => i.Checked)).IsEqualTo(1);
    }

    [Test]
    public async Task A_removal_takes_the_item_off_and_removing_it_again_is_refused()
    {
        var existing = CreateListFromTyped("oat milk");
        var id = existing.Items.Single().Id.ToString();

        var (list, outcomes) = Apply(existing, Add("unicorn glitter"), Remove(id), Remove(id));

        await Assert
            .That(GetStatuses(outcomes))
            .IsEquivalentTo(
                [
                    ShoppingChangeStatus.Added,
                    ShoppingChangeStatus.Removed,
                    ShoppingChangeStatus.NoSuchItem,
                ],
                CollectionOrdering.Matching
            );
        await Assert.That(outcomes[1].Item!.Text).IsEqualTo("Oat milk");
        await Assert.That(GetFoodIds(list)).IsEquivalentTo(["none"]);
    }

    [Test]
    public async Task The_items_a_batch_would_remove_are_the_distinct_ones_it_names_that_the_list_has()
    {
        var existing = CreateListFromTyped("oat milk", "flour");
        var oat = existing.Items[0].Id.ToString();
        ShoppingChange[] changes =
        [
            Add("lemons"),
            Remove(oat),
            Remove(oat),
            Remove(Guid.NewGuid().ToString()),
            Remove("not-an-id"),
            Check(existing.Items[1].Id.ToString()),
        ];

        await Assert.That(ShoppingBatch.HasRemoval(changes)).IsTrue();
        await Assert.That(ShoppingBatch.HasRemoval([Add("lemons"), Check(oat)])).IsFalse();
        await Assert
            .That(ShoppingBatch.FindItemsToRemove(existing, changes).Select(i => i.Text))
            .IsEquivalentTo(["Oat milk"]);
    }
}
