using System.ComponentModel;
using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Web.Auth;
using KungFood.Web.Mcp.Inputs;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class ShoppingTools(IMessageBus bus, IHttpContextAccessor http)
{
    [McpServerTool(
        Name = "get_shopping_list",
        Title = "Read the shopping list",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.ShoppingListOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Reads the household's shopping list: the items grouped by store aisle, each with what to buy, whether it is checked off and which recipes asked for it. "
            + "Amounts are worked out by the app's kitchen engine; use them as given. A total marked ~ is estimated from average weights. Read-only."
    )]
    public async Task<CallToolResult> GetShoppingList(CancellationToken cancellationToken = default)
    {
        var read = await bus.InvokeAsync<Result<ShoppingListView>>(
            new GetShoppingList(http.HttpContext!.GetCaller()),
            cancellationToken
        );
        return read.IsFailed
            ? McpReply.Error(read.Errors[0].Message)
            : ShoppingReply.From(read.Value);
    }

    [McpServerTool(
        Name = "update_shopping_list",
        Title = "Change the shopping list",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.ShoppingListUpdateOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeShoppingList)]
    [Description(
        "Changes the household's shopping list. One call takes 1 to 50 entries, applied in order: add (an item as a person would type it, "
            + "such as \"2 litres milk\"; the app reads the amount and matches it to a known food, joining an item already on the list), "
            + "check or uncheck (by the item id get_shopping_list gives), remove (by item id). It answers what happened to each entry and then the list as it now stands. "
            + "An entry that cannot be made is refused with a reason and the others still go on. Removing cannot be undone: if any entry is a remove and confirm is not true, "
            + "nothing at all is changed and the answer names the items it would remove. Ask the person before sending confirm true. Never remove an item the person did not ask you to."
    )]
    public async Task<CallToolResult> UpdateShoppingList(
        [Description("The entries, 1 to 50, applied in order.")]
            IReadOnlyList<ShoppingChangeEntry> changes,
        [Description(
            "True only when the person has agreed to the removals in this call. Default false."
        )]
            bool confirm = false,
        CancellationToken cancellationToken = default
    )
    {
        var update = await bus.InvokeAsync<Result<ShoppingListUpdate>>(
            new UpdateShoppingList(
                http.HttpContext!.GetCaller(),
                [
                    .. (changes ?? []).Select(c => new ShoppingChange(
                        c.Action switch
                        {
                            ShoppingChangeAction.Add => ShoppingChangeKind.Add,
                            ShoppingChangeAction.Check => ShoppingChangeKind.Check,
                            ShoppingChangeAction.Uncheck => ShoppingChangeKind.Uncheck,
                            _ => ShoppingChangeKind.Remove,
                        },
                        c.Text,
                        c.Id
                    )),
                ],
                confirm
            ),
            cancellationToken
        );
        return update.HasError<ShoppingBatchSizeInvalid>()
                ? McpReply.Error(
                    $"A call takes 1 to {ShoppingBatch.MaxChanges} entries; send the changes in smaller calls."
                )
            : update.IsFailed ? McpReply.Error(update.Errors[0].Message)
            : ShoppingUpdateReply.From(update.Value);
    }
}
