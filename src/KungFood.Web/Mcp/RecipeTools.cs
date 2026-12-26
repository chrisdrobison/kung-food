using System.ComponentModel;
using System.Globalization;
using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Web.Auth;
using KungFood.Web.Mcp.Inputs;
using Microsoft.AspNetCore.Authorization;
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
            + "forgiving typos, accents and word forms, best match first. Leave the query empty to list recipes by title, and give a cookbook id to search only within that cookbook. "
            + "Returns each recipe's id, title, tags and, when the match was not in the title, where it matched. Read-only."
    )]
    public async Task<CallToolResult> SearchRecipes(
        [Description(
            "Words to search for, such as \"lemon chicken\". Empty lists every recipe by title."
        )]
            string? query = null,
        [Description("Only recipes that have this tag, such as \"dinner\".")] string? tag = null,
        [Description("Only recipes in this cookbook, by the id list_cookbooks gives.")]
            string? cookbookId = null,
        [Description("How many recipes to return, 1 to 50. Default 10.")] int? limit = null,
        CancellationToken cancellationToken = default
    )
    {
        var wanted = limit ?? DefaultLimit;
        if (wanted is < 1 or > MaxLimit)
            return McpReply.Error($"limit must be a whole number from 1 to {MaxLimit}.");
        Guid? cookbook = null;
        if (!string.IsNullOrWhiteSpace(cookbookId))
        {
            if (!Guid.TryParse(cookbookId, out var parsed))
                return McpReply.Error(
                    "cookbookId must be a cookbook id such as the ones list_cookbooks gives. Use list_cookbooks to find one."
                );
            cookbook = parsed;
        }

        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(
                http.HttpContext!.GetCaller(),
                query,
                string.IsNullOrWhiteSpace(tag) ? null : [tag],
                cookbook
            ),
            cancellationToken
        );
        return listed.IsFailed
            ? McpReply.Error(DescribeError(listed.Errors[0]))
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
        "Reads one recipe: title, its version (save_recipe needs it to change the recipe), yield, times, ingredient groups with each line's amount worked out at the scale and in the units asked for, "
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
        if (!TryParseUnits(units, out var chosen))
            return McpReply.Error("units must be US, Metric or Weight.");

        var read = await bus.InvokeAsync<Result<ScaledRecipe>>(
            new GetScaledRecipe(
                http.HttpContext!.GetCaller(),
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
                    var error => DescribeError(error),
                }
            )
            : RecipeReply.From(read.Value);
    }

    [McpServerTool(
        Name = "save_recipe",
        Title = "Save a recipe",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.SavedRecipeOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeRecipes)]
    [Description(
        "Makes a new recipe in the household, or changes one. Leave id out to make a recipe; give id and the version get_recipe returned to change that recipe. "
            + "A change replaces the recipe WHOLE, as the app's editor does: everything you do not send (yield, times, notes, tags, any group, line or step) is removed, "
            + "and links from steps to ingredient lines made in the app are lost, so read the recipe with get_recipe first and send all of it back with your changes. "
            + "To change only the tags, use set_recipe_tags instead. A stale version is refused: read the recipe again. Every save is kept as a version the person can restore in the app; the tool never deletes a recipe and never touches its photo. "
            + "Write each ingredient line as a cook would (\"2 cups flour, sifted\") and send amounts as written: the server reads the amount, unit and food with the app's own parser, "
            + "so never convert, add up or scale amounts yourself. A line the parser cannot read is saved as written and named in unsureLines; tell the person to check those lines in the app. "
            + "A new recipe records that it was saved by an assistant through this access token, and the sourceUrl if you give one (only a link, never fetched). "
            + "If the household already has a recipe that looks like the new one, the new one is still saved and the answer names the other. Save only what the person has agreed to."
    )]
    public async Task<CallToolResult> SaveRecipe(
        [Description("The recipe's title, at most 200 characters.")] string title,
        [Description(
            "The ingredient groups, each with an optional name and its lines as a cook would write them."
        )]
            IReadOnlyList<IngredientGroupEntry> ingredientGroups,
        [Description("The step groups, each with an optional name and its steps as plain text.")]
            IReadOnlyList<StepGroupEntry> stepGroups,
        [Description(
            "The id of the recipe to change, as search_recipes gives it. Leave out to make a new recipe."
        )]
            string? id = null,
        [Description(
            "Required with id: the recipe's version as get_recipe gave it. Leave out when making a recipe."
        )]
            int? version = null,
        [Description("What it makes, in words, such as \"4 servings\" or \"Makes 24 cookies\".")]
            string? yield = null,
        [Description("Prep time in whole minutes, 1 to 10080.")] int? prepMinutes = null,
        [Description("Cook time in whole minutes, 1 to 10080.")] int? cookMinutes = null,
        [Description("Total time in whole minutes, 1 to 10080.")] int? totalMinutes = null,
        [Description("Notes on the recipe, up to 20, each at most 2000 characters.")]
            IReadOnlyList<string>? notes = null,
        [Description("Tags such as \"dinner\", up to 20.")] IReadOnlyList<string>? tags = null,
        [Description(
            "The web address the recipe came from, http or https, kept as a link and never fetched. Used only when making a recipe; a change keeps the recipe's source."
        )]
            string? sourceUrl = null,
        CancellationToken cancellationToken = default
    )
    {
        Guid? recipeId = null;
        if (id is not null)
        {
            if (!Guid.TryParse(id, out var parsed))
                return McpReply.Error(
                    "id must be a recipe id such as the ones search_recipes gives. Leave it out to make a new recipe."
                );
            recipeId = parsed;
        }

        var context = http.HttpContext!;
        var saved = await bus.InvokeAsync<Result<AssistantRecipeSaved>>(
            new SaveRecipeFromAssistant(
                context.GetCaller(),
                context.GetAssistantSource(),
                recipeId,
                version,
                title,
                [
                    .. (ingredientGroups ?? []).Select(g => new AssistantIngredientGroup(
                        g.Name,
                        g.Lines ?? []
                    )),
                ],
                [.. (stepGroups ?? []).Select(g => new AssistantStepGroup(g.Name, g.Steps ?? []))],
                yield,
                prepMinutes,
                cookMinutes,
                totalMinutes,
                notes,
                tags,
                sourceUrl
            ),
            cancellationToken
        );
        return saved.IsFailed
            ? McpReply.Error(
                saved.Errors[0] switch
                {
                    NoSuchRecipe =>
                        "There is no recipe with that id in this household. Use search_recipes to find one, or leave id out to make a new recipe.",
                    RecipeVersionConflict =>
                        "The recipe was changed since that version. Nothing was saved. Read it again with get_recipe and send your change again with the version it gives.",
                    RecipeInvalid invalid =>
                        $"Nothing was saved: {invalid.Field} {invalid.Reason}. Fix it and send the recipe again.",
                    RecipeTagInvalid invalid =>
                        $"Nothing was saved: {invalid.Field} is not a valid tag ({invalid.Problem}). Fix it and send the recipe again.",
                    var error => DescribeError(error),
                }
            )
            : SavedRecipeReply.From(saved.Value);
    }

    [McpServerTool(
        Name = "set_recipe_tags",
        Title = "Set a recipe's tags",
        ReadOnly = false,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.RecipeTagsOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeRecipes)]
    [Description(
        "Changes only the tags of one recipe; its title, ingredients, steps, times, notes and photo stay as they are. "
            + "Send the whole list of tags the recipe should have, in order: a tag it has that you leave out is removed, and an empty list removes them all. "
            + "search_recipes gives each recipe's tags now, and the answer gives the ones it had before. Reuse the household's own tags (get_planning_context lists them) where one fits. "
            + "Every change is kept as a version the person can restore in the app. Change only what the person has agreed to."
    )]
    public async Task<CallToolResult> SetRecipeTags(
        [Description("The recipe's id, as search_recipes gives it.")] string id,
        [Description(
            "Every tag the recipe should have, such as \"dinner\": up to 20, each at most 40 characters without a comma. Two that differ only in case or accents are the same tag."
        )]
            IReadOnlyList<string> tags,
        CancellationToken cancellationToken = default
    )
    {
        if (!Guid.TryParse(id, out var recipeId))
            return McpReply.Error(
                "id must be a recipe id such as the ones search_recipes gives. Use search_recipes to find one."
            );
        if (tags is null)
            return McpReply.Error(
                "tags is required: send every tag the recipe should have, or an empty list to remove them all."
            );

        var set = await bus.InvokeAsync<Result<RecipeTagsSet>>(
            new SetRecipeTags(http.HttpContext!.GetCaller(), recipeId, tags),
            cancellationToken
        );
        return set.IsFailed
            ? McpReply.Error(
                set.Errors[0] switch
                {
                    NoSuchRecipe =>
                        "Nothing was changed: there is no recipe with that id in this household. Use search_recipes to find one.",
                    RecipeVersionConflict =>
                        "Nothing was changed: the recipe kept changing while its tags were saved. Try again.",
                    RecipeTagInvalid invalid =>
                        $"Nothing was changed: {invalid.Field} is not a valid tag ({invalid.Problem}). Fix it and send the tags again.",
                    var error => DescribeError(error),
                }
            )
            : RecipeTagsReply.From(set.Value);
    }

    private static bool TryParseUnits(string? text, out RecipeUnits units)
    {
        units = RecipeUnits.Us;
        return string.IsNullOrWhiteSpace(text)
            || (Enum.TryParse(text.Trim(), ignoreCase: true, out units) && Enum.IsDefined(units));
    }

    private static string DescribeError(IError error) =>
        error switch
        {
            SearchTooLong => "The query is too long: use at most 200 characters.",
            _ => CookbookRefusals.DescribeRefusal(error),
        };
}
