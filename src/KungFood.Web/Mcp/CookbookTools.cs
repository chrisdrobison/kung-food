using System.ComponentModel;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Cookbooks;
using KungFood.Web.Auth;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class CookbookTools(IMessageBus bus, IHttpContextAccessor http)
{
    [McpServerTool(
        Name = "list_cookbooks",
        Title = "List cookbooks",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.CookbookListOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Lists the household's cookbooks by name, each with its id, description and how many recipes it holds. Read-only."
    )]
    public async Task<CallToolResult> ListCookbooks(CancellationToken cancellationToken = default)
    {
        var listed = await bus.InvokeAsync<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(http.HttpContext!.GetCaller()),
            cancellationToken
        );
        return CookbookReply.FromList(listed);
    }

    [McpServerTool(
        Name = "get_cookbook",
        Title = "Read a cookbook",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.CookbookOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Reads one cookbook: its recipes' ids and titles in the cookbook's own order. Use get_recipe with an id to read a recipe in full. Read-only."
    )]
    public async Task<CallToolResult> GetCookbook(
        [Description("The cookbook's id, as list_cookbooks gives it.")] string id,
        CancellationToken cancellationToken = default
    )
    {
        if (!Guid.TryParse(id, out var cookbookId))
            return McpReply.Error(
                "id must be a cookbook id such as the ones list_cookbooks gives. Use list_cookbooks to find one."
            );

        var read = await bus.InvokeAsync<Result<CookbookContents>>(
            new GetCookbook(http.HttpContext!.GetCaller(), cookbookId),
            cancellationToken
        );
        return read.IsFailed
            ? McpReply.Error(CookbookRefusals.DescribeRefusal(read.Errors[0]))
            : CookbookReply.From(read.Value);
    }
}
