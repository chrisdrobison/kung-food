using System.Text.Json;
using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool that makes and changes recipes and the permissions of every tool, with nothing behind them: each answer a handler can give is
/// stubbed at the bus (EdgeOnlySite). What saving does is tested on Postgres, in KungFood.Integration.Tests/Recipes.
/// </summary>
public class McpSavingARecipeOverTheApi
{
    private static readonly string[] Reading =
    [
        "get_cookbook",
        "get_planning_context",
        "get_recipe",
        "get_shopping_list",
        "get_week_plan",
        "list_cookbooks",
        "propose_week_plan",
        "search_recipes",
        "validate_week_plan",
    ];

    private static object BuildStewArguments(
        string title = "Smoky lentil stew",
        string[]? lines = null,
        string? id = null,
        int? version = null,
        string? sourceUrl = null
    ) =>
        new
        {
            title,
            ingredientGroups = new object[]
            {
                new { lines = lines ?? ["2 cups brown lentils, rinsed", "2 tbsp olive oil"] },
                new { name = "To finish", lines = new[] { "Salt, to taste" } },
            },
            stepGroups = new object[]
            {
                new { steps = new[] { "Heat the oil.", "Simmer for 25 minutes." } },
            },
            yield = "4 servings",
            prepMinutes = 10,
            cookMinutes = 30,
            totalMinutes = 40,
            notes = new[] { "Keeps for three days." },
            tags = new[] { "dinner" },
            id,
            version,
            sourceUrl,
        };

    private static AssistantRecipeSaved CreateSaveResult(
        Recipe recipe,
        bool made = true,
        IReadOnlyList<UnsureLine>? unsure = null,
        ImportDuplicate? resembles = null
    ) =>
        new(
            McpRecipeFixtures.CreateScaledRecipe(recipe, yield: "4 servings"),
            made,
            unsure ?? [],
            resembles
        );

    private static string[] ReadToolNames(McpAnswer a) =>
        [
            .. a
                .Result.GetProperty("tools")
                .EnumerateArray()
                .Select(t => t.GetProperty("name").GetString()!)
                .Order(),
        ];

    [Test]
    public async Task Each_combination_of_permissions_is_offered_exactly_the_tools_it_may_use()
    {
        using var site = new McpSite();
        var combinations = new (string Name, AccessTokenPermissions Held, string[] Extra)[]
        {
            ("none", AccessTokenPermissions.ReadOnly, []),
            ("shop", AccessTokenPermissions.ChangeShoppingList, ["update_shopping_list"]),
            ("plan", AccessTokenPermissions.ChangeWeekPlan, ["commit_week_plan"]),
            (
                "recipes",
                AccessTokenPermissions.ChangeRecipes,
                ["import_recipe", "save_recipe", "set_recipe_tags"]
            ),
            ("cook log", AccessTokenPermissions.ChangeCookLog, ["log_cook"]),
            (
                "shop and plan",
                AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan,
                ["commit_week_plan", "update_shopping_list"]
            ),
            (
                "recipes and shop",
                AccessTokenPermissions.ChangeRecipes | AccessTokenPermissions.ChangeShoppingList,
                ["import_recipe", "save_recipe", "set_recipe_tags", "update_shopping_list"]
            ),
            (
                "all",
                AccessTokenRules.AllPermissions,
                [
                    "commit_week_plan",
                    "import_recipe",
                    "log_cook",
                    "save_recipe",
                    "set_recipe_tags",
                    "update_shopping_list",
                ]
            ),
        };

        foreach (var (name, held, extra) in combinations)
        {
            var seen = ReadToolNames(await site.ListToolsAsync(site.IssueToken(held)));
            await Assert.That(seen).IsEquivalentTo([.. Reading, .. extra]).Because(name);
        }
    }

    [Test]
    public async Task The_tool_is_not_read_only_not_destructive_not_idempotent_and_closed_world_and_says_a_change_is_whole()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "save_recipe");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("title").GetString()).IsNotEmpty();
        var description = tool.GetProperty("description").GetString()!;
        await Assert.That(description).Contains("WHOLE");
        await Assert.That(description).Contains("never deletes");
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var input = tool.GetProperty("inputSchema").ToString();
        foreach (
            var field in new[]
            {
                "title",
                "ingredientGroups",
                "stepGroups",
                "id",
                "version",
                "yield",
                "prepMinutes",
                "cookMinutes",
                "totalMinutes",
                "notes",
                "tags",
                "sourceUrl",
                "lines",
                "steps",
            }
        )
            await Assert.That(input).Contains($"\"{field}\"").Because(field);
    }

    [Test]
    public async Task A_recipe_is_sent_to_be_made_as_the_token_with_its_name_and_the_lines_as_written_and_the_answer_gives_the_recipe_as_get_recipe_would()
    {
        using var site = new McpSite();
        var tokenId = Guid.NewGuid();
        var token = site.IssueToken(
            AccessTokenPermissions.ChangeRecipes,
            "Claude Code on my laptop",
            tokenId
        );
        var recipe = McpRecipeFixtures.CreatePancakes();
        site.Answer<SaveRecipeFromAssistant>(Result.Ok(CreateSaveResult(recipe)));

        var saved = await site.CallAsync(
            token,
            "save_recipe",
            BuildStewArguments(sourceUrl: "https://cooks.example/stew")
        );

        var sent = site.FindSent<SaveRecipeFromAssistant>().Single();
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(sent.Caller.AccountId).IsEqualTo(site.Account);
        await Assert
            .That(sent.Assistant)
            .IsEqualTo(new AssistantSource(tokenId, "Claude Code on my laptop"));
        await Assert.That(sent.RecipeId).IsNull();
        await Assert.That(sent.Version).IsNull();
        await Assert.That(sent.Title).IsEqualTo("Smoky lentil stew");
        await Assert.That(sent.IngredientGroups.Count).IsEqualTo(2);
        await Assert.That(sent.IngredientGroups[0].Name).IsNull();
        await Assert
            .That(sent.IngredientGroups[0].Lines.OfType<string>())
            .IsEquivalentTo(["2 cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert.That(sent.IngredientGroups[1].Name).IsEqualTo("To finish");
        await Assert
            .That(sent.IngredientGroups[1].Lines.OfType<string>())
            .IsEquivalentTo(["Salt, to taste"]);
        await Assert
            .That(sent.StepGroups.Single().Steps.OfType<string>())
            .IsEquivalentTo(["Heat the oil.", "Simmer for 25 minutes."]);
        await Assert.That(sent.Yield).IsEqualTo("4 servings");
        await Assert.That(sent.PrepMinutes).IsEqualTo(10);
        await Assert.That(sent.CookMinutes).IsEqualTo(30);
        await Assert.That(sent.TotalMinutes).IsEqualTo(40);
        await Assert.That(sent.Notes!).IsEquivalentTo(["Keeps for three days."]);
        await Assert.That(sent.Tags!).IsEquivalentTo(["dinner"]);
        await Assert.That(sent.SourceUrl).IsEqualTo("https://cooks.example/stew");
        await Assert.That(saved.IsToolError).IsFalse().Because(saved.Body);
        await Assert.That(saved.Structured.GetProperty("id").GetGuid()).IsEqualTo(recipe.Id);
        await Assert.That(saved.Structured.GetProperty("action").GetString()).IsEqualTo("made");
        await Assert.That(saved.Structured.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert
            .That(saved.Structured.GetProperty("unsureLines").GetArrayLength())
            .IsEqualTo(0);
        await Assert
            .That(saved.Structured.GetProperty("resembles").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        var read = saved.Structured.GetProperty("recipe");
        await Assert.That(read.GetProperty("id").GetGuid()).IsEqualTo(recipe.Id);
        await Assert.That(read.GetProperty("scale").GetString()).IsEqualTo("1");
        await Assert.That(read.GetProperty("units").GetString()).IsEqualTo("Us");
        await Assert.That(read.GetProperty("yield").GetString()).IsEqualTo("4 servings");
        var first = read.GetProperty("ingredientGroups")[0].GetProperty("lines")[0];
        await Assert.That(first.GetProperty("amount").GetString()).IsEqualTo("2 cups");
        await Assert.That(first.GetProperty("item").GetString()).Contains("all-purpose flour");
        await Assert.That(saved.Text).Contains("Made the recipe \"Pancakes\"");
        await Assert.That(saved.Text).Contains("# Pancakes");
    }

    [Test]
    public async Task A_recipe_saved_by_an_assistant_is_read_back_with_the_token_and_address_it_came_through()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var recipe = McpRecipeFixtures.CreatePancakes(
            provenance: new RecipeProvenance(
                new Uri("https://cooks.example/stew"),
                ExtractionSource.AssistantSaved,
                null,
                McpRecipeFixtures.Day,
                1,
                AssistantTokenName: "Claude Code on my laptop",
                AssistantTokenId: Guid.NewGuid()
            )
        );
        site.Answer<GetScaledRecipe>(Result.Ok(McpRecipeFixtures.CreateScaledRecipe(recipe)));

        var read = await site.CallAsync(token, "get_recipe", new { id = recipe.Id });

        await Assert
            .That(read.Structured.GetProperty("source").GetString())
            .IsEqualTo(
                "saved by an assistant through the access token Claude Code on my laptop, from https://cooks.example/stew"
            );
    }

    [Test]
    public async Task A_recipe_written_in_the_app_is_read_with_its_version()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var recipe = McpRecipeFixtures.CreatePancakes(version: 3);
        site.Answer<GetScaledRecipe>(Result.Ok(McpRecipeFixtures.CreateScaledRecipe(recipe)));

        var read = await site.CallAsync(token, "get_recipe", new { id = recipe.Id });

        await Assert.That(read.Structured.GetProperty("version").GetInt32()).IsEqualTo(3);
        await Assert.That(read.Text).Contains("Version 3");
    }

    [Test]
    public async Task A_line_the_parser_could_not_read_is_named_with_its_group_and_the_answer_says_to_have_the_member_check_it()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        site.Answer<SaveRecipeFromAssistant>(
            Result.Ok(
                CreateSaveResult(
                    McpRecipeFixtures.CreatePancakes(),
                    unsure: [new UnsureLine(1, null, "???")]
                )
            )
        );

        var saved = await site.CallAsync(
            token,
            "save_recipe",
            BuildStewArguments(lines: ["2 eggs", "???"])
        );

        var unsure = saved.Structured.GetProperty("unsureLines").EnumerateArray().Single();
        await Assert.That(unsure.GetProperty("text").GetString()).IsEqualTo("???");
        await Assert.That(unsure.GetProperty("groupNumber").GetInt32()).IsEqualTo(1);
        await Assert.That(unsure.GetProperty("group").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(saved.Structured.GetProperty("next").GetString()).Contains("check");
        await Assert.That(saved.Text).Contains("check these ingredient lines in the app");
        await Assert.That(saved.Text).Contains("???");
    }

    [Test]
    public async Task A_recipe_like_one_the_household_has_is_answered_with_the_other_named()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        var other = Guid.NewGuid();
        site.Answer<SaveRecipeFromAssistant>(
            Result.Ok(
                CreateSaveResult(
                    McpRecipeFixtures.CreatePancakes(),
                    resembles: McpRecipeFixtures.CreateSimilarDuplicate(other)
                )
            )
        );

        var second = await site.CallAsync(token, "save_recipe", BuildStewArguments());

        var resembles = second.Structured.GetProperty("resembles");
        await Assert.That(resembles.GetProperty("id").GetGuid()).IsEqualTo(other);
        await Assert
            .That(resembles.GetProperty("title").GetString())
            .IsEqualTo("Smoky lentil stew");
        await Assert.That(second.Text).Contains("looks like a recipe the household already has");
    }

    [Test]
    public async Task A_change_sends_the_id_and_the_version_and_the_answer_says_it_was_changed()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        var recipe = McpRecipeFixtures.CreatePancakes(version: 2);
        site.Answer<SaveRecipeFromAssistant>(Result.Ok(CreateSaveResult(recipe, made: false)));

        var changed = await site.CallAsync(
            token,
            "save_recipe",
            BuildStewArguments(title: "Lentil stew", id: recipe.Id.ToString(), version: 1)
        );

        var sent = site.FindSent<SaveRecipeFromAssistant>().Single();
        await Assert.That(sent.RecipeId).IsEqualTo(recipe.Id);
        await Assert.That(sent.Version).IsEqualTo(1);
        await Assert.That(sent.Title).IsEqualTo("Lentil stew");
        await Assert.That(changed.IsToolError).IsFalse().Because(changed.Body);
        await Assert
            .That(changed.Structured.GetProperty("action").GetString())
            .IsEqualTo("changed");
        await Assert.That(changed.Structured.GetProperty("version").GetInt32()).IsEqualTo(2);
        await Assert.That(changed.Text).Contains("Changed the recipe").And.Contains("version 2");
    }

    [Test]
    public async Task Each_refusal_of_a_save_is_a_tool_error_that_says_what_to_do_and_that_nothing_was_saved()
    {
        (IError Refusal, string[] Expected)[] refusals =
        [
            (new RecipeVersionConflict(), ["get_recipe", "Nothing was saved"]),
            (new NoSuchRecipe(), ["no recipe with that id"]),
            (new RecipeInvalid("title", "is required"), ["Nothing was saved", "title is required"]),
            (
                new RecipeInvalid("ingredientGroups[0].lines[1].text", "is required"),
                ["ingredientGroups[0].lines[1].text"]
            ),
            (new RecipeInvalid("version", "is required to change a recipe"), ["version"]),
            (
                new RecipeTagInvalid("tags[0]", TagProblem.HasComma),
                ["Nothing was saved", "tags[0] is not a valid tag", "HasComma"]
            ),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
            site.Answer<SaveRecipeFromAssistant>(Result.Fail<AssistantRecipeSaved>(refusal));

            var answer = await site.CallAsync(token, "save_recipe", BuildStewArguments());

            await Assert.That(answer.IsToolError).IsTrue();
            foreach (var part in expected)
                await Assert.That(answer.Text).Contains(part);
        }
    }

    [Test]
    public async Task A_recipe_id_that_is_not_an_id_is_a_tool_error_and_sends_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);

        var answer = await site.CallAsync(
            token,
            "save_recipe",
            BuildStewArguments(id: "chili", version: 1)
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("id must be a recipe id");
        await Assert.That(site.FindSent<SaveRecipeFromAssistant>()).IsEmpty();
    }

    [Test]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    [Arguments(AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan)]
    public async Task A_token_without_the_permission_is_refused_and_nothing_is_sent(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var answer = await site.CallAsync(token, "save_recipe", BuildStewArguments());

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<SaveRecipeFromAssistant>()).IsEmpty();
    }
}
