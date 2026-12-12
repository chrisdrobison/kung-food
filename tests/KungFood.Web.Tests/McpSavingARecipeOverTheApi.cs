using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace KungFood.Web.Tests;

// /mcp driven as a client would: the tool that makes and changes recipes, and who may see and use it.
public class McpSavingARecipeOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Caller Member = new(Account, Household);

    private static readonly string[] Reading =
    [
        "get_recipe",
        "get_shopping_list",
        "get_week_plan",
        "propose_week_plan",
        "search_recipes",
    ];

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository, InMemoryRecipePhotoRepository>();
            })
        );

    private static IMessageBus Bus(WebApplicationFactory<Program> site) =>
        site.Services.CreateScope().ServiceProvider.GetRequiredService<IMessageBus>();

    private static async Task<string> Token(
        WebApplicationFactory<Program> site,
        AccessTokenPermissions permissions,
        string name = "Claude Code on my laptop"
    ) =>
        (
            await Bus(site)
                .InvokeAsync<Result<IssuedAccessToken>>(
                    new MakeAccessToken(Member, name, permissions)
                )
        )
            .Value
            .Secret;

    private static Task<string> Writer(WebApplicationFactory<Program> site) =>
        Token(site, AccessTokenPermissions.ChangeRecipes);

    private static string[] Names(McpAnswer a) =>
        [
            .. a
                .Result.GetProperty("tools")
                .EnumerateArray()
                .Select(t => t.GetProperty("name").GetString()!)
                .Order(),
        ];

    private static object Stew(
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

    private static async Task<Recipe> Read(
        WebApplicationFactory<Program> site,
        Guid id,
        Guid? household = null
    ) =>
        (
            await Bus(site)
                .InvokeAsync<Result<Recipe>>(
                    new GetRecipe(new Caller(Account, household ?? Household), id)
                )
        ).Value;

    [Test]
    public async Task Each_combination_of_permissions_is_offered_exactly_the_tools_it_may_use()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var combinations = new (string Name, AccessTokenPermissions Held, string[] Extra)[]
        {
            ("none", AccessTokenPermissions.ReadOnly, []),
            ("shop", AccessTokenPermissions.ChangeShoppingList, ["update_shopping_list"]),
            ("plan", AccessTokenPermissions.ChangeWeekPlan, ["commit_week_plan"]),
            ("recipes", AccessTokenPermissions.ChangeRecipes, ["save_recipe"]),
            (
                "recipes and shop",
                AccessTokenPermissions.ChangeRecipes | AccessTokenPermissions.ChangeShoppingList,
                ["save_recipe", "update_shopping_list"]
            ),
            (
                "all",
                AccessTokenRules.AllPermissions,
                ["commit_week_plan", "save_recipe", "update_shopping_list"]
            ),
        };

        foreach (var (name, held, extra) in combinations)
        {
            var token = await Token(site, held);
            var seen = Names(await McpWire.PostAsync(client, $"Bearer {token}", "tools/list"));
            await Assert.That(seen).IsEquivalentTo([.. Reading, .. extra]).Because(name);
        }
    }

    [Test]
    public async Task The_tool_is_not_read_only_not_destructive_not_idempotent_and_closed_world_and_says_a_change_is_whole()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);

        var listed = await McpWire.PostAsync(client, $"Bearer {token}", "tools/list");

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
    public async Task A_recipe_is_made_with_its_lines_read_by_the_server_and_the_answer_gives_the_recipe_as_get_recipe_would()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);

        var saved = await McpWire.CallAsync(client, token, "save_recipe", Stew());

        await Assert.That(saved.IsToolError).IsFalse().Because(saved.Body);
        var id = saved.Structured.GetProperty("id").GetGuid();
        await Assert.That(saved.Structured.GetProperty("action").GetString()).IsEqualTo("made");
        await Assert.That(saved.Structured.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert
            .That(saved.Structured.GetProperty("unsureLines").GetArrayLength())
            .IsEqualTo(0);
        var recipe = saved.Structured.GetProperty("recipe");
        await Assert.That(recipe.GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert.That(recipe.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert.That(recipe.GetProperty("scale").GetString()).IsEqualTo("1");
        await Assert.That(recipe.GetProperty("units").GetString()).IsEqualTo("Us");
        await Assert.That(recipe.GetProperty("yield").GetString()).IsEqualTo("4 servings");
        var first = recipe.GetProperty("ingredientGroups")[0].GetProperty("lines")[0];
        await Assert.That(first.GetProperty("amount").GetString()).IsEqualTo("2 cups");
        await Assert.That(first.GetProperty("item").GetString()).Contains("brown lentils");
        await Assert.That(saved.Text).Contains("Made the recipe \"Smoky lentil stew\"");
        await Assert.That(saved.Text).Contains("# Smoky lentil stew");

        var read = await McpWire.CallAsync(client, token, "get_recipe", new { id });
        await Assert.That(read.Structured.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert
            .That(read.Structured.GetProperty("ingredientGroups").ToString())
            .IsEqualTo(recipe.GetProperty("ingredientGroups").ToString());
        var stored = await Read(site, id);
        await Assert
            .That(stored.IngredientGroups[0].Lines[0].Quantity)
            .IsEqualTo(Kitchen.Quantity.Exact(new Kitchen.Rational(2), Kitchen.Unit.Cup));
        await Assert.That(stored.Tags).IsEquivalentTo(["dinner"]);
    }

    [Test]
    public async Task A_recipe_made_records_the_token_s_name_and_the_source_and_get_recipe_says_so()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);

        var saved = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(sourceUrl: "https://cooks.example/stew")
        );

        var id = saved.Structured.GetProperty("id").GetGuid();
        var provenance = (await Read(site, id)).Provenance!;
        await Assert.That(provenance.Method).IsEqualTo(ExtractedMethod.AssistantSaved);
        await Assert.That(provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.AssistantTokenId).IsNotNull();
        await Assert.That(provenance.SourceUrl).IsEqualTo(new Uri("https://cooks.example/stew"));
        var read = await McpWire.CallAsync(client, token, "get_recipe", new { id });
        await Assert
            .That(read.Structured.GetProperty("source").GetString())
            .IsEqualTo(
                "saved by an assistant through the access token Claude Code on my laptop, from https://cooks.example/stew"
            );
    }

    [Test]
    public async Task A_line_the_parser_cannot_read_is_named_with_its_group_and_the_answer_says_to_have_the_member_check_it()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);

        var saved = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(lines: ["2 eggs", "???"])
        );

        var unsure = saved.Structured.GetProperty("unsureLines").EnumerateArray().Single();
        await Assert.That(unsure.GetProperty("text").GetString()).IsEqualTo("???");
        await Assert.That(unsure.GetProperty("groupNumber").GetInt32()).IsEqualTo(1);
        await Assert
            .That(unsure.GetProperty("group").ValueKind)
            .IsEqualTo(System.Text.Json.JsonValueKind.Null);
        await Assert.That(saved.Structured.GetProperty("next").GetString()).Contains("check");
        await Assert.That(saved.Text).Contains("check these ingredient lines in the app");
        await Assert.That(saved.Text).Contains("???");
    }

    [Test]
    public async Task A_recipe_like_one_the_household_has_is_still_saved_and_the_answer_names_the_other()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);
        var first = await McpWire.CallAsync(client, token, "save_recipe", Stew());

        var second = await McpWire.CallAsync(client, token, "save_recipe", Stew());

        var resembles = second.Structured.GetProperty("resembles");
        await Assert
            .That(resembles.GetProperty("id").GetGuid())
            .IsEqualTo(first.Structured.GetProperty("id").GetGuid());
        await Assert
            .That(resembles.GetProperty("title").GetString())
            .IsEqualTo("Smoky lentil stew");
        await Assert.That(second.Text).Contains("looks like a recipe the household already has");
        await Assert
            .That(first.Structured.GetProperty("resembles").ValueKind)
            .IsEqualTo(System.Text.Json.JsonValueKind.Null);
        var found = await McpWire.CallAsync(
            client,
            token,
            "search_recipes",
            new { query = "lentil" }
        );
        await Assert.That(found.Structured.GetProperty("count").GetInt32()).IsEqualTo(2);
    }

    [Test]
    public async Task A_recipe_is_changed_with_the_version_get_recipe_gave_and_the_old_version_is_kept()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);
        var made = await McpWire.CallAsync(client, token, "save_recipe", Stew());
        var id = made.Structured.GetProperty("id").GetGuid();
        var read = await McpWire.CallAsync(client, token, "get_recipe", new { id });
        var version = read.Structured.GetProperty("version").GetInt32();

        var changed = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(
                title: "Lentil stew",
                lines: ["2 cups red lentils"],
                id: id.ToString(),
                version: version
            )
        );

        await Assert.That(changed.IsToolError).IsFalse().Because(changed.Body);
        await Assert
            .That(changed.Structured.GetProperty("action").GetString())
            .IsEqualTo("changed");
        await Assert.That(changed.Structured.GetProperty("version").GetInt32()).IsEqualTo(2);
        await Assert.That(changed.Structured.GetProperty("id").GetGuid()).IsEqualTo(id);
        var stored = await Read(site, id);
        await Assert.That(stored.Title).IsEqualTo("Lentil stew");
        await Assert
            .That(stored.Provenance!.AssistantTokenName)
            .IsEqualTo("Claude Code on my laptop");
        var versions = await site
            .Services.GetRequiredService<IRecipeRepository>()
            .ListVersionsAsync(Household, id);
        await Assert.That(versions.Select(v => v.Version)).IsEquivalentTo([2, 1]);
    }

    [Test]
    public async Task A_stale_version_is_refused_with_a_message_to_read_the_recipe_again_and_nothing_changes()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);
        var made = await McpWire.CallAsync(client, token, "save_recipe", Stew());
        var id = made.Structured.GetProperty("id").GetGuid();
        await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(title: "Second", id: id.ToString(), version: 1)
        );

        var stale = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(title: "Third", id: id.ToString(), version: 1)
        );

        await Assert.That(stale.IsToolError).IsTrue();
        await Assert.That(stale.Text).Contains("get_recipe");
        await Assert.That(stale.Text).Contains("Nothing was saved");
        await Assert.That((await Read(site, id)).Title).IsEqualTo("Second");
    }

    [Test]
    public async Task A_change_with_no_version_or_a_version_with_no_id_is_a_tool_error_naming_the_version()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);
        var made = await McpWire.CallAsync(client, token, "save_recipe", Stew());
        var id = made.Structured.GetProperty("id").GetGuid();

        var noVersion = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(id: id.ToString())
        );
        var noId = await McpWire.CallAsync(client, token, "save_recipe", Stew(version: 1));

        await Assert.That(noVersion.IsToolError).IsTrue();
        await Assert.That(noVersion.Text).Contains("version");
        await Assert.That(noId.IsToolError).IsTrue();
        await Assert.That(noId.Text).Contains("version");
    }

    [Test]
    public async Task A_rule_broken_comes_back_as_a_tool_error_naming_what_to_fix_and_saves_nothing()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);

        var noTitle = await McpWire.CallAsync(client, token, "save_recipe", Stew(title: " "));
        var badLine = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(lines: ["2 eggs", ""])
        );
        var badAddress = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(sourceUrl: "ftp://x.example/y")
        );

        await Assert.That(noTitle.IsToolError).IsTrue();
        await Assert.That(noTitle.Text).Contains("title");
        await Assert.That(badLine.IsToolError).IsTrue();
        await Assert.That(badLine.Text).Contains("ingredientGroups[0].lines[1].text");
        await Assert.That(badAddress.IsToolError).IsTrue();
        await Assert.That(badAddress.Text).Contains("sourceUrl");
        var found = await McpWire.CallAsync(client, token, "search_recipes", new { });
        await Assert.That(found.Structured.GetProperty("count").GetInt32()).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_id_that_is_not_an_id_or_is_another_households_is_no_such_recipe()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Writer(site);
        var theirs = (
            await Bus(site)
                .InvokeAsync<Result<Recipe>>(
                    new CreateRecipe(new Caller(Account, Elsewhere), "Theirs", [], [])
                )
        ).Value;

        var other = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(id: theirs.Id.ToString(), version: 1)
        );
        var notAnId = await McpWire.CallAsync(
            client,
            token,
            "save_recipe",
            Stew(id: "chili", version: 1)
        );

        await Assert.That(other.IsToolError).IsTrue();
        await Assert.That(other.Text).Contains("no recipe with that id");
        await Assert.That(notAnId.IsToolError).IsTrue();
        await Assert.That((await Read(site, theirs.Id, Elsewhere)).Title).IsEqualTo("Theirs");
    }

    [Test]
    public async Task A_token_without_the_permission_is_refused_and_nothing_is_saved()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var readOnly = await Token(site, AccessTokenPermissions.ReadOnly);
        var other = await Token(
            site,
            AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan
        );

        foreach (var token in new[] { readOnly, other })
        {
            var answer = await McpWire.CallAsync(client, token, "save_recipe", Stew());

            var error = answer.Message!.Value.GetProperty("error");
            await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
            await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        }
        var writer = await Writer(site);
        var found = await McpWire.CallAsync(client, writer, "search_recipes", new { });
        await Assert.That(found.Structured.GetProperty("count").GetInt32()).IsEqualTo(0);
    }

    [Test]
    public async Task Get_recipe_gives_the_version_a_recipe_written_in_the_app_has()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Token(site, AccessTokenPermissions.ReadOnly);
        var written = (
            await Bus(site).InvokeAsync<Result<Recipe>>(new CreateRecipe(Member, "Toast", [], []))
        ).Value;

        var read = await McpWire.CallAsync(client, token, "get_recipe", new { id = written.Id });

        await Assert.That(read.Structured.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert.That(read.Text).Contains("Version 1");
    }
}
