using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace KungFood.Web.Tests;

// The whole host in process, with /mcp driven as a client would: JSON-RPC over HTTP with a bearer token.
public class McpOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly string[] ReadTools =
    [
        "get_recipe",
        "get_shopping_list",
        "get_week_plan",
        "propose_week_plan",
        "search_recipes",
    ];

    [Test]
    public async Task The_tool_list_has_exactly_the_five_read_only_tools_each_with_a_title_a_description_and_the_hints()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);

        var answer = await McpWire.PostAsync(client, $"Bearer {token}", "tools/list");

        var tools = answer.Result.GetProperty("tools").EnumerateArray().ToList();
        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(tools.Select(t => t.GetProperty("name").GetString()!).Order())
            .IsEquivalentTo(ReadTools);
        foreach (var tool in tools)
        {
            var name = tool.GetProperty("name").GetString()!;
            var hints = tool.GetProperty("annotations");
            await Assert.That(tool.GetProperty("title").GetString()).IsNotEmpty().Because(name);
            await Assert
                .That(tool.GetProperty("description").GetString()!.Length)
                .IsGreaterThan(40)
                .Because(name);
            await Assert
                .That(hints.GetProperty("readOnlyHint").GetBoolean())
                .IsTrue()
                .Because(name);
            await Assert
                .That(hints.GetProperty("destructiveHint").GetBoolean())
                .IsFalse()
                .Because(name);
            await Assert
                .That(hints.GetProperty("openWorldHint").GetBoolean())
                .IsFalse()
                .Because(name);
            await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue().Because(name);
        }
    }

    [Test]
    public async Task The_server_can_be_initialised()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);

        var answer = await McpWire.PostAsync(
            client,
            $"Bearer {token}",
            "initialize",
            new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "test", version = "1" },
            }
        );

        await Assert
            .That(answer.Result.GetProperty("serverInfo").GetProperty("name").GetString())
            .IsEqualTo("kung-food");
        await Assert
            .That(answer.Result.GetProperty("capabilities").TryGetProperty("tools", out _))
            .IsTrue();
    }

    [Test]
    public async Task Search_finds_a_recipe_with_the_same_search_as_the_app_and_gives_id_title_and_tags_as_text_and_structure()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var pancakes = await Write(site, Household, "Buttermilk pancakes", tags: ["breakfast"]);
        await Write(site, Household, "Lentil soup");

        var answer = await McpWire.CallAsync(
            client,
            token,
            "search_recipes",
            new { query = "pancake" }
        );

        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Text).Contains("Buttermilk pancakes");
        await Assert.That(answer.Text).Contains(pancakes.Id.ToString());
        await Assert.That(answer.Text).DoesNotContain("Lentil soup");
        var hit = answer.Structured.GetProperty("recipes").EnumerateArray().Single();
        await Assert.That(hit.GetProperty("id").GetGuid()).IsEqualTo(pancakes.Id);
        await Assert.That(hit.GetProperty("title").GetString()).IsEqualTo("Buttermilk pancakes");
        await Assert.That(hit.GetProperty("tags")[0].GetString()).IsEqualTo("breakfast");
        await Assert.That(answer.Structured.GetProperty("count").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task Search_can_filter_by_tag_and_limit_and_with_no_query_lists_the_recipes()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        await Write(site, Household, "Apple pie", tags: ["dessert"]);
        await Write(site, Household, "Banana bread", tags: ["dessert"]);
        await Write(site, Household, "Chili", tags: ["dinner"]);

        var desserts = await McpWire.CallAsync(
            client,
            token,
            "search_recipes",
            new { tag = "dessert" }
        );
        var one = await McpWire.CallAsync(client, token, "search_recipes", new { limit = 1 });
        var tooMany = await McpWire.CallAsync(client, token, "search_recipes", new { limit = 51 });

        await Assert.That(desserts.Structured.GetProperty("count").GetInt32()).IsEqualTo(2);
        await Assert.That(one.Structured.GetProperty("count").GetInt32()).IsEqualTo(1);
        await Assert.That(tooMany.IsToolError).IsTrue();
        await Assert.That(tooMany.Text).Contains("limit");
    }

    [Test]
    public async Task Get_recipe_gives_the_recipe_at_a_scale_in_units_worked_out_by_the_kitchen_engine()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var recipe = await Write(
            site,
            Household,
            "Pancakes",
            yield: new YieldDraft(4, 1, null, null, "servings")
        );

        var asWritten = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new { id = recipe.Id }
        );
        var scaled = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new { id = recipe.Id, scale = "3/2" }
        );
        var servings = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new { id = recipe.Id, servings = 6 }
        );
        var metric = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new { id = recipe.Id, units = "metric" }
        );
        var weight = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new { id = recipe.Id, units = "Weight" }
        );

        await Assert.That(asWritten.IsToolError).IsFalse();
        await Assert.That(asWritten.Text).Contains("# Pancakes");
        await Assert.That(asWritten.Text).Contains("- 2 cups all-purpose flour");
        await Assert.That(asWritten.Text).Contains("Makes: 4 servings");
        await Assert.That(asWritten.Text).Contains("1. Mix.");
        await Assert.That(asWritten.Text).Contains("- Best warm.");
        await Assert.That(scaled.Text).Contains("- 3 cups all-purpose flour");
        await Assert.That(scaled.Structured.GetProperty("scale").GetString()).IsEqualTo("3/2");
        await Assert.That(servings.Text).Contains("- 3 cups all-purpose flour");
        await Assert.That(servings.Text).Contains("Makes: 6 servings");
        await Assert.That(metric.Text).Contains("- 475 mL all-purpose flour");
        await Assert.That(weight.Text).Contains("- ~250 g all-purpose flour");
        await Assert.That(weight.Text).Contains("estimate");
        await Assert
            .That(weight.Structured.GetProperty("hasEstimatedWeights").GetBoolean())
            .IsTrue();
        await Assert
            .That(asWritten.Structured.GetProperty("hasEstimatedWeights").GetBoolean())
            .IsFalse();
        var line = asWritten.Structured.GetProperty("ingredientGroups")[0].GetProperty("lines")[0];
        await Assert.That(line.GetProperty("amount").GetString()).IsEqualTo("2 cups");
        await Assert.That(line.GetProperty("item").GetString()).IsEqualTo("all-purpose flour");
    }

    [Test]
    [Arguments("not-an-id", null, null, "id must be a recipe id")]
    [Arguments("known", "abc", null, "3/2")]
    [Arguments("known", "0", null, "3/2")]
    [Arguments("known", null, "furlongs", "units must be")]
    [Arguments("unknown", null, null, "no recipe with that id")]
    public async Task A_bad_input_is_a_tool_error_with_a_message_that_says_what_to_do_not_an_exception(
        string id,
        string? scale,
        string? units,
        string expected
    )
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var recipe = await Write(site, Household, "Pancakes");
        var sent = id switch
        {
            "known" => recipe.Id.ToString(),
            "unknown" => Guid.NewGuid().ToString(),
            _ => id,
        };

        var answer = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new
            {
                id = sent,
                scale,
                units,
            }
        );

        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text.ToLowerInvariant()).Contains(expected.ToLowerInvariant());
    }

    [Test]
    public async Task Servings_for_a_recipe_with_no_yield_amount_is_a_tool_error()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var recipe = await Write(site, Household, "Pancakes");

        var answer = await McpWire.CallAsync(
            client,
            token,
            "get_recipe",
            new { id = recipe.Id, servings = 6 }
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("yield");
    }

    [Test]
    public async Task The_week_plan_gives_each_day_of_the_week_with_its_meals_and_defaults_to_the_current_week()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var recipe = await Write(site, Household, "Pancakes");
        var wednesday = new DateOnly(2026, 12, 9);
        await Plan(
            site,
            Household,
            wednesday,
            PlannedMealKind.Recipe,
            recipe,
            "Double batch",
            scale: new Rational(2)
        );
        await Plan(
            site,
            Household,
            wednesday.AddDays(1),
            PlannedMealKind.EatingOut,
            null,
            "Pizza night"
        );

        var answer = await McpWire.CallAsync(
            client,
            token,
            "get_week_plan",
            new { date = "2026-12-10" }
        );
        var current = await McpWire.CallAsync(client, token, "get_week_plan");

        await Assert.That(answer.IsToolError).IsFalse();
        await Assert
            .That(answer.Structured.GetProperty("week").GetString())
            .IsEqualTo("2026-12-07");
        var days = answer.Structured.GetProperty("days").EnumerateArray().ToList();
        await Assert.That(days.Count).IsEqualTo(7);
        await Assert.That(days[0].GetProperty("weekday").GetString()).IsEqualTo("Monday");
        var meal = days[2].GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Pancakes");
        await Assert.That(meal.GetProperty("scale").GetString()).IsEqualTo("2");
        await Assert.That(meal.GetProperty("note").GetString()).IsEqualTo("Double batch");
        await Assert
            .That(days[3].GetProperty("meals")[0].GetProperty("kind").GetString())
            .IsEqualTo("eating-out");
        await Assert.That(answer.Text).Contains("Wednesday 2026-12-09");
        await Assert.That(answer.Text).Contains("Pancakes");
        await Assert.That(answer.Text).Contains("Eating out");
        await Assert.That(current.IsToolError).IsFalse();
        await Assert
            .That(DateOnly.Parse(current.Structured.GetProperty("week").GetString()!).DayOfWeek)
            .IsEqualTo(DayOfWeek.Monday);
    }

    [Test]
    public async Task A_date_that_is_not_a_date_is_a_tool_error()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);

        var answer = await McpWire.CallAsync(
            client,
            token,
            "get_week_plan",
            new { date = "next tuesday" }
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("yyyy-MM-dd");
    }

    [Test]
    public async Task The_shopping_list_gives_the_items_by_aisle_with_amounts_and_checked_state()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var bus = Bus(site);
        await bus.InvokeAsync<object>(
            new AddShoppingItem(new Caller(Account, Household), "2 lemons")
        );
        await bus.InvokeAsync<object>(
            new AddShoppingItem(new Caller(Account, Household), "oat milk")
        );

        var answer = await McpWire.CallAsync(client, token, "get_shopping_list");

        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Structured.GetProperty("itemCount").GetInt32()).IsEqualTo(2);
        await Assert.That(answer.Structured.GetProperty("checkedCount").GetInt32()).IsEqualTo(0);
        await Assert.That(answer.Text.ToLowerInvariant()).Contains("lemon");
        await Assert.That(answer.Text).Contains("[ ]");
    }

    [Test]
    public async Task A_token_of_one_household_never_reaches_another_through_any_tool()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var mine = await MakeToken(site, Household);
        var theirRecipe = await Write(site, Elsewhere, "Their secret stew");
        await Plan(
            site,
            Elsewhere,
            new DateOnly(2026, 12, 9),
            PlannedMealKind.Recipe,
            theirRecipe,
            "theirs"
        );
        await Bus(site)
            .InvokeAsync<object>(
                new AddShoppingItem(new Caller(Account, Elsewhere), "their caviar")
            );

        var search = await McpWire.CallAsync(
            client,
            mine,
            "search_recipes",
            new { query = "stew" }
        );
        var listAll = await McpWire.CallAsync(client, mine, "search_recipes");
        var read = await McpWire.CallAsync(client, mine, "get_recipe", new { id = theirRecipe.Id });
        var plan = await McpWire.CallAsync(
            client,
            mine,
            "get_week_plan",
            new { date = "2026-12-09" }
        );
        var shopping = await McpWire.CallAsync(client, mine, "get_shopping_list");

        await Assert.That(search.Structured.GetProperty("count").GetInt32()).IsEqualTo(0);
        await Assert.That(listAll.Structured.GetProperty("count").GetInt32()).IsEqualTo(0);
        await Assert.That(read.IsToolError).IsTrue();
        await Assert.That(read.Text).DoesNotContain("stew");
        await Assert.That(plan.Text).DoesNotContain("theirs");
        await Assert.That(plan.Text).DoesNotContain("stew");
        await Assert.That(shopping.Text).DoesNotContain("caviar");
    }

    [Test]
    public async Task Using_a_token_records_when_it_was_last_used()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        var bus = Bus(site);
        var caller = new Caller(Account, Household);

        await McpWire.PostAsync(client, $"Bearer {token}", "tools/list");

        var listed = (
            await bus.InvokeAsync<Result<IReadOnlyList<AccessToken>>>(new ListAccessTokens(caller))
        ).Value;
        await Assert.That(listed.Single().LastUsedAt).IsNotNull();
    }

    [Test]
    public async Task No_token_is_a_401_with_a_bearer_challenge()
    {
        using var site = Site();
        using var client = site.CreateClient();

        var answer = await McpWire.PostAsync(client, null, "tools/list");

        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(answer.Response.Headers.WwwAuthenticate.ToString()).IsEqualTo("Bearer");
    }

    [Test]
    public async Task A_malformed_unknown_wrongly_prefixed_and_revoked_token_and_one_whose_member_left_all_get_the_same_401()
    {
        var members = new Members();
        using var site = Site(members);
        using var client = site.CreateClient();
        var bus = Bus(site);
        var revoked = await Issue(site, Household);
        await bus.InvokeAsync<Result>(
            new RevokeAccessToken(new Caller(Account, Household), revoked.Token.Id)
        );
        var leaver = Guid.NewGuid();
        members.Join(Household, leaver);
        var left = await Issue(site, Household, leaver);
        members.Leave(Household, leaver);
        var good = await MakeToken(site, Household);
        string?[] bad =
        [
            "Bearer ",
            "Bearer nonsense",
            $"Bearer {AccessTokenRules.NewSecret()}",
            $"Bearer {good}x",
            $"Basic {good}",
            good,
            $"Bearer {revoked.Secret}",
            $"Bearer {left.Secret}",
        ];

        var answers = new List<McpAnswer>();
        foreach (var header in bad)
            answers.Add(await McpWire.PostAsync(client, header, "tools/list"));
        var works = await McpWire.PostAsync(client, $"Bearer {good}", "tools/list");

        foreach (var answer in answers)
        {
            await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert
                .That(answer.Response.Headers.WwwAuthenticate.ToString())
                .IsEqualTo("Bearer");
            await Assert.That(WithoutTrace(answer.Body)).IsEqualTo(WithoutTrace(answers[0].Body));
        }
        await Assert.That(works.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_signed_in_session_alone_never_authenticates_mcp()
    {
        using var site = Site(signedInByDefault: true);
        using var client = site.CreateClient();
        client.DefaultRequestHeaders.Add(TestAccountAuthentication.Header, Account.ToString());
        var signedIn = await client.GetAsync("/api/auth/me");

        var answer = await McpWire.PostAsync(client, null, "tools/list");
        var call = await McpWire.PostAsync(
            client,
            null,
            "tools/call",
            new { name = "get_shopping_list", arguments = new { } }
        );

        await Assert.That(signedIn.StatusCode).IsNotEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(answer.Response.Headers.WwwAuthenticate.ToString()).IsEqualTo("Bearer");
        await Assert.That(call.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_token_does_not_open_the_api_and_a_get_of_mcp_is_not_the_web_apps_page()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await MakeToken(site, Household);
        using var api = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/households/{Household}/recipes"
        );
        api.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var apiAnswer = await client.SendAsync(api);
        var get = await client.GetAsync("/mcp");

        await Assert.That(apiAnswer.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await get.Content.ReadAsStringAsync()).DoesNotContain("<div id=\"app\">");
    }

    private static string WithoutTrace(string body) =>
        System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", "");

    private static IMessageBus Bus(WebApplicationFactory<Program> site) =>
        site.Services.CreateScope().ServiceProvider.GetRequiredService<IMessageBus>();

    private static async Task<IssuedAccessToken> Issue(
        WebApplicationFactory<Program> site,
        Guid household,
        Guid? account = null
    ) =>
        (
            await Bus(site)
                .InvokeAsync<Result<IssuedAccessToken>>(
                    new MakeAccessToken(new Caller(account ?? Account, household), "Laptop")
                )
        ).Value;

    private static async Task<string> MakeToken(
        WebApplicationFactory<Program> site,
        Guid household
    ) => (await Issue(site, household)).Secret;

    private static async Task<Recipe> Write(
        WebApplicationFactory<Program> site,
        Guid household,
        string title,
        string[]? tags = null,
        YieldDraft? yield = null
    ) =>
        (
            await Bus(site)
                .InvokeAsync<Result<Recipe>>(
                    new CreateRecipe(
                        new Caller(Account, household),
                        title,
                        [
                            new IngredientGroupDraft(
                                null,
                                [
                                    new IngredientLineDraft(
                                        "2 cups all-purpose flour",
                                        2,
                                        1,
                                        "cup",
                                        "all-purpose flour",
                                        null
                                    ),
                                ]
                            ),
                        ],
                        [new StepGroupDraft(null, [new StepDraft("Mix.")])],
                        Facts: new RecipeFactsDraft(yield, Notes: ["Best warm."], Tags: tags)
                    )
                )
        ).Value;

    private static Task Plan(
        WebApplicationFactory<Program> site,
        Guid household,
        DateOnly day,
        PlannedMealKind kind,
        Recipe? recipe,
        string note,
        Rational? scale = null
    ) =>
        site
            .Services.GetRequiredService<IWeekPlanRepository>()
            .UpdateAsync(household, WeekPlanRules.MondayOf(day), plan =>
                WeekPlanRules.Add(
                    plan,
                    new PlannedMeal(
                        Guid.NewGuid(),
                        day,
                        0,
                        kind,
                        recipe?.Id,
                        recipe?.Title,
                        scale ?? Rational.One,
                        [Account],
                        note
                    )
                )
            );

    private static WebApplicationFactory<Program> Site(
        Members? members = null,
        bool signedInByDefault = false
    ) =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipes>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository, InMemoryRecipePhotoRepository>();
                services.RemoveAll<IAccessTokenRepository>();
                services.AddSingleton<IAccessTokenRepository, InMemoryAccessTokenRepository>();
                if (members is not null)
                {
                    services.RemoveAll<IHouseholdRepository>();
                    services.AddSingleton<IHouseholdRepository>(members);
                }
                if (signedInByDefault)
                    services
                        .AddAuthentication(options =>
                        {
                            options.DefaultAuthenticateScheme = TestAccountAuthentication.Name;
                            options.DefaultChallengeScheme = TestAccountAuthentication.Name;
                        })
                        .AddScheme<
                            Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
                            TestAccountAuthentication
                        >(TestAccountAuthentication.Name, _ => { });
            })
        );

    // Everyone is a member of every household until they leave it.
    private sealed class Members : IHouseholdRepository
    {
        private readonly HashSet<(Guid, Guid)> _left = [];

        public void Join(Guid household, Guid account) => _left.Remove((household, account));

        public void Leave(Guid household, Guid account) => _left.Add((household, account));

        public Task<Household?> FindAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<Household?>(new Household(householdId, "Test", []));

        public Task<bool> IsMemberAsync(
            Guid householdId,
            Guid accountId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(!_left.Contains((householdId, accountId)));

        public Task<IReadOnlyList<Household>> ForAccountAsync(
            Guid accountId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();
    }
}
