using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>
/// What may be done to a shopping list, as pure functions: each gives the new list and leaves the old one as it was
/// ([ADR 0048](../../../doc/decisions/0048-shopping-list.md)).
/// </summary>
public static class ShoppingListRules
{
    public const int TextMaxLength = 1000;

    /// <summary>The text of a hand-added item, trimmed; null when nothing is left.</summary>
    public static string? CleanText(string? typed) =>
        string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();

    public static ShoppingTextProblem? FindTextProblem(string? typed) =>
        CleanText(typed) switch
        {
            null => ShoppingTextProblem.Missing,
            { Length: > TextMaxLength } => ShoppingTextProblem.TooLong,
            _ => null,
        };

    /// <summary>
    /// The list with the entries on it. An entry whose food the catalogue knows joins the first unchecked item of the same food; any
    /// other entry, and a known food whose items are all checked, makes an item of its own.
    /// </summary>
    public static ShoppingList Add(
        ShoppingList list,
        IEnumerable<ShoppingEntry> entries,
        DateTimeOffset now,
        Guid? newItemId = null
    )
    {
        List<ShoppingItem> items = [.. list.Items];
        foreach (var entry in entries)
        {
            var at = entry.FoodId is null
                ? -1
                : items.FindIndex(i => !i.Checked && i.FoodId == entry.FoodId);
            if (at >= 0)
                items[at] = items[at] with
                {
                    Contributions = [.. items[at].Contributions, entry.Contribution],
                };
            else
                items.Add(
                    new ShoppingItem(
                        newItemId ?? Guid.CreateVersion7(),
                        entry.FoodId,
                        entry.Text,
                        false,
                        now,
                        [entry.Contribution]
                    )
                );
        }
        return list with { Items = items };
    }

    /// <summary>
    /// Adds the entry under an id made by the sender: the id of the new item, or of the line when it joins an existing item. Null when
    /// the list already has that id, so sending the same entry again changes nothing.
    /// </summary>
    public static ShoppingList? AddOnce(
        ShoppingList list,
        Guid id,
        ShoppingEntry entry,
        DateTimeOffset now
    ) =>
        list.Items.Any(i => i.Id == id || i.Contributions.Any(c => c.Id == id))
            ? null
            : Add(
                list,
                [entry with { Contribution = entry.Contribution with { Id = id } }],
                now,
                id
            );

    /// <summary>
    /// The ids of the unchecked items of <paramref name="after"/> for which <paramref name="before"/> has no unchecked item of the same
    /// food (for an unknown food, the same text) with the same amount.
    /// </summary>
    public static IReadOnlyList<Guid> FindChangedItems(
        ShoppingList before,
        ShoppingList after,
        FoodCatalogue catalogue
    )
    {
        var had = before
            .Items.Where(i => !i.Checked)
            .ToLookup(BuildItemKey, i => SumAmount(i, FindFood(i, catalogue)));
        return
        [
            .. after
                .Items.Where(item =>
                {
                    if (item.Checked)
                        return false;
                    var amount = SumAmount(item, FindFood(item, catalogue));
                    return !had[BuildItemKey(item)].Any(a => IsSameAmount(a, amount));
                })
                .Select(i => i.Id),
        ];
    }

    /// <summary>
    /// The ids in <paramref name="to"/> of the items of <paramref name="from"/> named by <paramref name="ids"/>: the same id, or else the
    /// unchecked item of the same food or text that was made anew. An item with neither is dropped.
    /// </summary>
    public static IReadOnlyList<Guid> FindSameItems(
        ShoppingList from,
        IReadOnlyList<Guid> ids,
        ShoppingList to
    )
    {
        var kept = to.Items.Select(i => i.Id).ToHashSet();
        var earlier = from.Items.ToDictionary(i => i.Id);
        var made = to.Items.Where(i => !i.Checked && !earlier.ContainsKey(i.Id)).ToList();
        var found = new List<Guid>();
        foreach (var id in ids)
            if (kept.Contains(id))
                found.Add(id);
            else if (made.Find(i => BuildItemKey(i) == BuildItemKey(earlier[id])) is { } remade)
            {
                made.Remove(remade);
                found.Add(remade.Id);
            }
        return found;
    }

    /// <summary>
    /// What the entries need on their own, merged and grouped as a list of only them is read, each with the ids of its ingredient lines.
    /// </summary>
    public static IReadOnlyList<ThingsToBuyAisle> GroupThingsToBuy(
        IReadOnlyList<ShoppingEntry> entries,
        FoodCatalogue catalogue
    )
    {
        var lineIds = entries
            .Where(e => e.LineId is not null)
            .ToDictionary(e => e.Contribution.Id, e => e.LineId!.Value);
        return
        [
            .. BuildView(Add(ShoppingList.Empty, entries, default), catalogue)
                .Aisles.Select(a => new ThingsToBuyAisle(
                    a.Aisle,
                    [
                        .. a.Items.Select(i => new ThingToBuy(
                            i.Item.Text,
                            i.Item.FoodId,
                            i.Amount,
                            [
                                .. i
                                    .Item.Contributions.Where(c => lineIds.ContainsKey(c.Id))
                                    .Select(c => lineIds[c.Id])
                                    .Distinct(),
                            ]
                        )),
                    ]
                )),
        ];
    }

    private static (string? FoodId, string? Text) BuildItemKey(ShoppingItem item) =>
        item.FoodId is null ? (null, item.Text) : (item.FoodId, null);

    private static bool IsSameAmount(ShoppingAmount one, ShoppingAmount other) =>
        one.Estimate == other.Estimate && one.Parts.SequenceEqual(other.Parts);

    public static bool HasRecipe(ShoppingList list, Guid recipeId) =>
        list.Items.Any(i => i.Contributions.Any(c => c.RecipeId == recipeId));

    /// <summary>The list without the recipe's contributions; an item left with none goes.</summary>
    public static ShoppingList WithoutRecipe(ShoppingList list, Guid recipeId) =>
        list with
        {
            Items =
            [
                .. list
                    .Items.Select(i =>
                        i with
                        {
                            Contributions = [.. i.Contributions.Where(c => c.RecipeId != recipeId)],
                        }
                    )
                    .Where(i => i.Contributions.Count > 0),
            ],
        };

    /// <summary>The recipe's earlier contributions replaced by the entries, so adding a recipe again never counts it twice.</summary>
    public static ShoppingList ReplaceRecipe(
        ShoppingList list,
        Guid recipeId,
        IEnumerable<ShoppingEntry> entries,
        DateTimeOffset now
    ) => Add(WithoutRecipe(list, recipeId), entries, now);

    /// <summary>Each recipe's earlier contributions replaced by its entries, one recipe after another, as one new list.</summary>
    public static ShoppingList ReplaceRecipes(
        ShoppingList list,
        IEnumerable<(Guid RecipeId, IReadOnlyList<ShoppingEntry> Entries)> recipes,
        DateTimeOffset now
    ) =>
        recipes.Aggregate(list, (current, recipe) =>
            ReplaceRecipe(current, recipe.RecipeId, recipe.Entries, now)
        );

    /// <summary>The list with the item checked or unchecked; null when it has no such item.</summary>
    public static ShoppingList? SetChecked(ShoppingList list, Guid itemId, bool isChecked) =>
        list.Items.Any(i => i.Id == itemId)
            ? list with
            {
                Items =
                [
                    .. list.Items.Select(i => i.Id == itemId ? i with { Checked = isChecked } : i),
                ],
            }
            : null;

    /// <summary>The list without the item; null when it has no such item.</summary>
    public static ShoppingList? Delete(ShoppingList list, Guid itemId) =>
        list.Items.Any(i => i.Id == itemId)
            ? list with
            {
                Items = [.. list.Items.Where(i => i.Id != itemId)],
            }
            : null;

    public static ShoppingList ClearChecked(ShoppingList list) =>
        list with
        {
            Items = [.. list.Items.Where(i => !i.Checked)],
        };

    /// <summary>
    /// The list grouped by aisle in the catalogue's order, the items the catalogue does not know last; within an aisle unchecked
    /// items first, each by name. An item whose food the catalogue no longer has is read as unknown.
    /// </summary>
    public static ShoppingListView BuildView(ShoppingList list, FoodCatalogue catalogue) =>
        new(
            [
                .. list
                    .Items.Select(item =>
                    {
                        var food = FindFood(item, catalogue);
                        return (Item: item, Food: food, Amount: SumAmount(item, food));
                    })
                    .GroupBy(i => i.Food?.Aisle)
                    .OrderBy(g => g.Key is null ? int.MaxValue : (int)g.Key.Value)
                    .Select(g => new ShoppingAisle(
                        g.Key,
                        [
                            .. g.OrderBy(i => i.Item.Checked)
                                .ThenBy(i => i.Item.Text, StringComparer.InvariantCultureIgnoreCase)
                                .ThenBy(i => i.Item.AddedAt)
                                .ThenBy(i => i.Item.Id)
                                .Select(i => new ShoppingItemView(i.Item, i.Amount)),
                        ]
                    )),
            ],
            list.Version
        );

    private static Food? FindFood(ShoppingItem item, FoodCatalogue catalogue) =>
        item.FoodId is null ? null : catalogue.Find(item.FoodId);

    private static ShoppingAmount SumAmount(ShoppingItem item, Food? food) =>
        ShoppingSum.Sum(
            [.. item.Contributions.Select(c => new ShoppingLine(c.Quantity, c.LineText))],
            [.. (food?.Portions ?? []).Select(p => p.ToWeightPortion())],
            food?.Unsized
        );
}
