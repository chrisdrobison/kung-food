using KungFood.Domain.Foods;

namespace KungFood.Domain.Shopping;

/// <summary>A batch of changes to a shopping list, each made by the same rules as the one-at-a-time commands.</summary>
public static class ShoppingBatch
{
    public const int MaxChanges = 50;

    public static bool HasRemoval(IEnumerable<ShoppingChange> changes) =>
        changes.Any(c => c.Kind == ShoppingChangeKind.Remove);

    /// <summary>The distinct items on the list that the removals in the batch name.</summary>
    public static IReadOnlyList<ShoppingItem> FindItemsToRemove(
        ShoppingList list,
        IEnumerable<ShoppingChange> changes
    )
    {
        var ids = changes
            .Where(c => c.Kind == ShoppingChangeKind.Remove)
            .Select(c => Guid.TryParse(c.ItemId, out var id) ? id : Guid.Empty)
            .ToHashSet();
        return [.. list.Items.Where(i => ids.Contains(i.Id))];
    }

    /// <summary>The list after every entry in order, and what became of each. An entry that cannot be made is refused and the rest go on.</summary>
    public static (ShoppingList List, IReadOnlyList<ShoppingChangeOutcome> Outcomes) Apply(
        ShoppingList list,
        IEnumerable<ShoppingChange> changes,
        FoodCatalogue catalogue,
        DateTimeOffset now
    )
    {
        var outcomes = new List<ShoppingChangeOutcome>();
        foreach (var change in changes)
        {
            var (next, outcome) = change.Kind switch
            {
                ShoppingChangeKind.Add => AddOne(list, change, catalogue, now),
                ShoppingChangeKind.Check => SetChecked(list, change, true),
                ShoppingChangeKind.Uncheck => SetChecked(list, change, false),
                _ => RemoveOne(list, change),
            };
            list = next;
            outcomes.Add(outcome);
        }
        return (list, outcomes);
    }

    private static (ShoppingList, ShoppingChangeOutcome) AddOne(
        ShoppingList list,
        ShoppingChange change,
        FoodCatalogue catalogue,
        DateTimeOffset now
    )
    {
        if (ShoppingListRules.FindTextProblem(change.Text) is { } problem)
            return (
                list,
                Refused(
                    change,
                    problem == ShoppingTextProblem.Missing
                        ? ShoppingChangeStatus.TextMissing
                        : ShoppingChangeStatus.TextTooLong
                )
            );

        var entry = ShoppingEntries.FromText(change.Text!, catalogue);
        var added = ShoppingListRules.Add(list, [entry], now);
        var item = added.Items.First(i => i.Contributions.Any(c => c.Id == entry.Contribution.Id));
        var joined = list.Items.Any(i => i.Id == item.Id);
        return (
            added,
            new ShoppingChangeOutcome(
                change,
                joined ? ShoppingChangeStatus.AddedToExisting : ShoppingChangeStatus.Added,
                item
            )
        );
    }

    private static (ShoppingList, ShoppingChangeOutcome) SetChecked(
        ShoppingList list,
        ShoppingChange change,
        bool isChecked
    )
    {
        if (!Guid.TryParse(change.ItemId, out var id) || id == Guid.Empty)
            return (list, Refused(change, ShoppingChangeStatus.ItemIdInvalid));
        if (ShoppingListRules.SetChecked(list, id, isChecked) is not { } next)
            return (list, Refused(change, ShoppingChangeStatus.NoSuchItem));
        return (
            next,
            new ShoppingChangeOutcome(
                change,
                isChecked ? ShoppingChangeStatus.Checked : ShoppingChangeStatus.Unchecked,
                next.Items.Single(i => i.Id == id)
            )
        );
    }

    private static (ShoppingList, ShoppingChangeOutcome) RemoveOne(
        ShoppingList list,
        ShoppingChange change
    )
    {
        if (!Guid.TryParse(change.ItemId, out var id) || id == Guid.Empty)
            return (list, Refused(change, ShoppingChangeStatus.ItemIdInvalid));
        if (ShoppingListRules.Delete(list, id) is not { } next)
            return (list, Refused(change, ShoppingChangeStatus.NoSuchItem));
        return (
            next,
            new ShoppingChangeOutcome(
                change,
                ShoppingChangeStatus.Removed,
                list.Items.Single(i => i.Id == id)
            )
        );
    }

    private static ShoppingChangeOutcome Refused(
        ShoppingChange change,
        ShoppingChangeStatus status
    ) => new(change, status, null);
}
