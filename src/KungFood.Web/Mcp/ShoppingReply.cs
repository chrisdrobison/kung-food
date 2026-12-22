using System.Text;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class ShoppingReply
{
    public static CallToolResult From(ShoppingListView list)
    {
        var output = BuildOutput(list);
        return McpReply.Success(FormatText(output), output);
    }

    public static ShoppingListOutput BuildOutput(ShoppingListView list)
    {
        var aisles = list
            .Aisles.Select(a => new ShoppingAisleOutput(
                a.Aisle is { } aisle ? SplitPascalCase(aisle.ToString()) : null,
                [.. a.Items.Select(ToItemOutput)]
            ))
            .ToList();
        var items = aisles.SelectMany(a => a.Items).ToList();
        return new ShoppingListOutput(items.Count, items.Count(i => i.Checked), aisles);
    }

    private static ShoppingItemOutput ToItemOutput(ShoppingItemView view) =>
        new(
            view.Item.Id,
            view.Item.Text,
            view.Item.Checked,
            FormatAmount(view.Amount),
            view.Amount.Estimate,
            [.. view.Item.Contributions.Select(c => c.RecipeTitle).OfType<string>().Distinct()]
        );

    private static string? FormatAmount(ShoppingAmount amount) =>
        amount.Parts.Count == 0
            ? null
            : (amount.Estimate ? "~" : "")
                + string.Join(
                    " + ",
                    amount.Parts.Select(p =>
                        QuantityDisplay
                            .Display(p, amount.Estimate ? UnitSystem.Metric : UnitSystem.Us)
                            .Text
                    )
                );

    private static string SplitPascalCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {c}" : c.ToString()));

    public static string FormatText(ShoppingListOutput list)
    {
        if (list.ItemCount == 0)
            return "The shopping list is empty.";

        var text = new StringBuilder();
        text.AppendLine(
            $"Shopping list: {list.ItemCount} {(list.ItemCount == 1 ? "item" : "items")}, {list.CheckedCount} checked off."
        );
        foreach (var aisle in list.Aisles)
        {
            text.AppendLine($"{aisle.Aisle ?? "Other"}:");
            foreach (var item in aisle.Items)
                text.AppendLine(
                    $"  [{(item.Checked ? "x" : " ")}] {item.Name}{(item.Amount is null ? "" : $": {item.Amount}")}{(item.Recipes.Count > 0 ? $" (for {string.Join(", ", item.Recipes)})" : "")} [id {item.Id}]"
                );
        }
        if (list.Aisles.Any(a => a.Items.Any(i => i.AmountIsEstimate)))
            text.AppendLine(
                "~ marks a total estimated from USDA average weights. It is an estimate, not a measured weight."
            );
        return text.ToString().TrimEnd();
    }
}
