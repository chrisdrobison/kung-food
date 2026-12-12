using System.ComponentModel;
using System.Globalization;
using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Web.Auth;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class RecipeTools(IMessageBus bus, IHttpContextAccessor http)
{
    private const int DefaultLimit = 10;
    private const int MaxLimit = 50;

    [McpServerTool(
        Name = "search_recipes",
        Title = "Search recipes",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.RecipeSearchOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Searches the household's recipes the way the app's search box does: by title, ingredient lines, notes, steps and tags, "
            + "forgiving typos, accents and word forms, best match first. Leave the query empty to list recipes by title. "
            + "Returns each recipe's id, title, tags and, when the match was not in the title, where it matched. Read-only."
    )]
    public async Task<CallToolResult> SearchRecipes(
        [Description(
            "Words to search for, such as \"lemon chicken\". Empty lists every recipe by title."
        )]
            string? query = null,
        [Description("Only recipes that have this tag, such as \"dinner\".")] string? tag = null,
        [Description("How many recipes to return, 1 to 50. Default 10.")] int? limit = null,
        CancellationToken cancellationToken = default
    )
    {
        var wanted = limit ?? DefaultLimit;
        if (wanted is < 1 or > MaxLimit)
            return McpReply.Error($"limit must be a whole number from 1 to {MaxLimit}.");

        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(
                http.HttpContext!.Caller(),
                query,
                string.IsNullOrWhiteSpace(tag) ? null : [tag]
            ),
            cancellationToken
        );
        return listed.IsFailed
            ? McpReply.Error(Words(listed.Errors[0]))
            : SearchReply.From(query, [.. listed.Value.Take(wanted)]);
    }

    [McpServerTool(
        Name = "get_recipe",
        Title = "Read a recipe",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.RecipeOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Reads one recipe: title, yield, times, ingredient groups with each line's amount worked out at the scale and in the units asked for, "
            + "steps, notes, tags and where it came from. Amounts are exact and worked out by the app's own kitchen engine, so use them as given "
            + "and do not recalculate. Weights marked ~ are estimates from average weights, not measured. Give a scale or servings, not both. Read-only."
    )]
    public async Task<CallToolResult> GetRecipe(
        [Description("The recipe's id, as search_recipes gives it.")] string id,
        [Description(
            "An exact scale such as \"3/2\", \"2\" or \"1.5\". Omit for the recipe as written."
        )]
            string? scale = null,
        [Description(
            "Servings wanted, such as 6. Only for a recipe whose yield has an amount; it is scaled by the yield. Omit for the recipe as written."
        )]
            decimal? servings = null,
        [Description("US, Metric or Weight (grams, with estimates marked ~). Default US.")]
            string? units = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!Guid.TryParse(id, out var recipeId))
            return McpReply.Error(
                "id must be a recipe id such as the ones search_recipes gives. Use search_recipes to find one."
            );
        if (!TryUnits(units, out var chosen))
            return McpReply.Error("units must be US, Metric or Weight.");

        var read = await bus.InvokeAsync<Result<ScaledRecipe>>(
            new GetScaledRecipe(
                http.HttpContext!.Caller(),
                recipeId,
                scale,
                servings?.ToString(CultureInfo.InvariantCulture),
                chosen
            ),
            cancellationToken
        );
        return read.IsFailed
            ? McpReply.Error(
                read.Errors[0] switch
                {
                    NoSuchRecipe =>
                        "There is no recipe with that id in this household. Use search_recipes to find one.",
                    RecipeScaleInvalid invalid => invalid.Message,
                    var error => Words(error),
                }
            )
            : RecipeReply.From(read.Value);
    }

    private static bool TryUnits(string? text, out RecipeUnits units)
    {
        units = RecipeUnits.Us;
        return string.IsNullOrWhiteSpace(text)
            || (Enum.TryParse(text.Trim(), ignoreCase: true, out units) && Enum.IsDefined(units));
    }

    private static string Words(IError error) =>
        error switch
        {
            SearchTooLong => "The query is too long: use at most 200 characters.",
            _ => error.Message,
        };
}
