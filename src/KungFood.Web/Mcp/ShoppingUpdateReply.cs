using System.Text;
using KungFood.Domain.Shopping;
using KungFood.Web.Mcp.Outputs;
using ModelContextProtocol.Protocol;

namespace KungFood.Web.Mcp;

internal static class ShoppingUpdateReply
{
    public static CallToolResult From(ShoppingListUpdate update)
    {
        var results = update.Outcomes.Select((o, i) => ToResultOutput(i + 1, o)).ToList();
        var output = new ShoppingListUpdateOutput(
            update.Applied && update.Outcomes.Any(o => o.Item is not null),
            !update.Applied,
            results,
            [.. update.WouldRemove.Select(ToItemRef)],
            ShoppingReply.BuildOutput(update.List)
        );
        return McpReply.Success(FormatText(output), output);
    }

    private static ShoppingChangeResultOutput ToResultOutput(
        int position,
        ShoppingChangeOutcome outcome
    )
    {
        var item = outcome.Item;
        var name = item?.Text;
        var (result, message) = outcome.Status switch
        {
            ShoppingChangeStatus.Added => ("added", $"Added {name}."),
            ShoppingChangeStatus.AddedToExisting => (
                "joined",
                $"Added to the item already on the list: {name}."
            ),
            ShoppingChangeStatus.Checked => ("checked", $"Checked off {name}."),
            ShoppingChangeStatus.Unchecked => ("unchecked", $"Unchecked {name}."),
            ShoppingChangeStatus.Removed => ("removed", $"Removed {name}."),
            ShoppingChangeStatus.TextMissing => ("refused", "Refused: there was no text to add."),
            ShoppingChangeStatus.TextTooLong => (
                "refused",
                $"Refused: the text is longer than {ShoppingListRules.TextMaxLength} characters."
            ),
            ShoppingChangeStatus.ItemIdInvalid => (
                "refused",
                $"Refused: \"{outcome.Change.ItemId}\" is not an item id; use an id from get_shopping_list."
            ),
            _ => ("refused", $"Refused: the list has no item with id {outcome.Change.ItemId}."),
        };
        return new ShoppingChangeResultOutput(
            position,
            FormatAction(outcome.Change.Kind),
            result,
            message,
            item is null ? null : ToItemRef(item)
        );
    }

    private static string FormatAction(ShoppingChangeKind kind) =>
        kind switch
        {
            ShoppingChangeKind.Add => "add",
            ShoppingChangeKind.Check => "check",
            ShoppingChangeKind.Uncheck => "uncheck",
            _ => "remove",
        };

    private static ShoppingItemRefOutput ToItemRef(ShoppingItem item) => new(item.Id, item.Text);

    private static string FormatText(ShoppingListUpdateOutput update)
    {
        var text = new StringBuilder();
        if (update.NeedsConfirmation)
        {
            text.AppendLine(
                "Nothing was changed: this call removes items, and removing needs confirmation."
            );
            text.AppendLine(
                update.WouldRemove.Count == 0
                    ? "None of the ids named an item on the list."
                    : "It would remove:"
            );
            foreach (var item in update.WouldRemove)
                text.AppendLine($"  {item.Name} [id {item.Id}]");
            text.AppendLine(
                "Ask the person whether to remove these. If they agree, send the same call again with confirm true; every entry is then applied."
            );
        }
        else
        {
            foreach (var result in update.Results)
                text.AppendLine($"{result.Position}. {result.Action}: {result.Message}");
            if (!update.Changed)
                text.AppendLine("Nothing on the list changed.");
        }
        text.AppendLine();
        text.Append(ShoppingReply.FormatText(update.List));
        return text.ToString().TrimEnd();
    }
}
