using System.ComponentModel;
using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.Shopping;
using KungFood.Web.Auth;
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
            new GetShoppingList(http.HttpContext!.Caller()),
            cancellationToken
        );
        return read.IsFailed
            ? McpReply.Error(read.Errors[0].Message)
            : ShoppingReply.From(read.Value);
    }
}
