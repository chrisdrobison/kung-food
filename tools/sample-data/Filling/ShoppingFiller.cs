using KungFood.Contracts;

namespace KungFood.SampleData.Filling;

/// <summary>Fills an empty shopping list from recipes and hand-written items.</summary>
public static class ShoppingFiller
{
    public static async Task FillShoppingAsync(Account account, Tally tally)
    {
        if (account.Data.Shopping is not { } wanted)
            return;

        var path = account.BuildPath("shopping-list");
        var list = await account.Api.GetAsync<ShoppingListDetail>(path, "Shopping list");
        if (list.Aisles.Any(a => a.Items.Count > 0))
        {
            foreach (var _ in list.Aisles.SelectMany(a => a.Items))
                tally.CountKept();
            return;
        }

        foreach (var key in wanted.Recipes ?? [])
            list = await account.Api.PutAsync<ShoppingListDetail>(
                $"{path}/recipes/{account.FindRecipeId(key)}",
                new AddRecipeToShoppingListRequest(null, null),
                $"Shopping for {key}"
            );
        foreach (var text in wanted.Items ?? [])
            list = await account.Api.PostAsync<ShoppingListDetail>(
                $"{path}/items",
                new NewShoppingItem(text),
                $"Shopping item {text}"
            );

        var items = list.Aisles.SelectMany(a => a.Items).ToList();
        foreach (var _ in items)
            tally.CountAdded();
        foreach (var text in wanted.Checked ?? [])
        {
            var item = items.FirstOrDefault(i => IsWrittenAs(i, text))
                ?? throw new SampleDataException($"Shopping list: there is no item \"{text}\".");
            await account.Api.PutAsync(
                $"{path}/items/{item.Id}/checked",
                new ShoppingItemChecked(true),
                $"Ticking {text}"
            );
        }
    }

    /// <summary>Whether an item came from this written line; the list may name it by its food.</summary>
    private static bool IsWrittenAs(ShoppingItemDetail item, string text) =>
        item
            .Contributions.Select(c => c.LineText)
            .Append(item.Text)
            .Any(written => written.Equals(text, StringComparison.OrdinalIgnoreCase));
}
