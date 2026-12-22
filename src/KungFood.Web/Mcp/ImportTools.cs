using System.ComponentModel;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Web.Auth;
using KungFood.Web.Hosting;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class ImportTools(
    IMessageBus bus,
    IHttpContextAccessor http,
    IConfiguration configuration
)
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(20);

    [McpServerTool(
        Name = "import_recipe",
        Title = "Import a recipe",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = true,
        OutputSchemaType = typeof(Outputs.ImportedRecipeOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeRecipes)]
    [Description(
        "Imports a recipe from a web page or pasted text the way the app's import does. Nothing is saved as a recipe: the member reviews and saves the draft in the app. "
            + "Send the address or the text as you have it: do not rewrite, convert or scale amounts. "
            + "Use save_recipe instead only when the member has agreed to the exact recipe in this conversation."
    )]
    public async Task<CallToolResult> ImportRecipe(
        [Description("The recipe page's address, http or https. Send url or text, not both.")]
            string? url = null,
        [Description("The recipe as pasted text. Send url or text, not both.")] string? text = null,
        CancellationToken cancellationToken = default
    )
    {
        var hasUrl = !string.IsNullOrWhiteSpace(url);
        var hasText = !string.IsNullOrWhiteSpace(text);
        if (hasUrl == hasText)
            return McpReply.Error(
                hasUrl
                    ? "Send url or text, not both. Nothing was imported."
                    : "Send url or text. Nothing was imported."
            );

        var caller = http.HttpContext!.GetCaller();
        var started = await bus.InvokeAsync<Result<Import>>(
            new StartImport(caller, hasUrl ? url : null, hasText ? text : null),
            cancellationToken
        );
        if (started.IsFailed)
            return McpReply.Error(
                started.Errors[0] switch
                {
                    ImportUrlInvalid =>
                        "url must be a full http or https address such as https://example.com/recipe. Nothing was imported.",
                    ImportTextInvalid =>
                        $"text must hold a recipe of 1 to {ImportRules.TextMaxLength:N0} characters. Nothing was imported.",
                    ImportSourceAmbiguous => "Send url or text, not both. Nothing was imported.",
                    var error => $"{error.Message}. Nothing was imported.",
                }
            );

        var waited = await bus.InvokeAsync<Result<Import>>(
            new AwaitImport(caller, started.Value.Id, MaxWait),
            cancellationToken
        );
        return ImportedRecipeReply.From(
            waited.IsSuccess ? waited.Value : started.Value,
            PublicOrigin.From(configuration)
        );
    }
}
