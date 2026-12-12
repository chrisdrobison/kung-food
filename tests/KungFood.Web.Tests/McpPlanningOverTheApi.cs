using System.Text.Json;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace KungFood.Web.Tests;

// /mcp driven as a client would: proposing a week for any token and adding meals for a token that may change the plan.
public class McpPlanningOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Caller Member = new(Account, Household);
    private static readonly DateOnly Monday = WeekPlanRules.MondayOf(new DateOnly(2090, 6, 4));

    private static string Day(int fromMonday) => Monday.AddDays(fromMonday).ToString("yyyy-MM-dd");

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipes>();
                services.RemoveAll<IHouseholdRepository>();
                services.AddSingleton<IHouseholdRepository>(new OneMember(Account));
            })
        );

    private static IMessageBus Bus(WebApplicationFactory<Program> site) =>
        site.Services.CreateScope().ServiceProvider.GetRequiredService<IMessageBus>();

    private static async Task<string> Token(
        WebApplicationFactory<Program> site,
        AccessTokenPermissions permissions
    ) =>
        (
            await Bus(site)
                .InvokeAsync<Result<IssuedAccessToken>>(
                    new MakeAccessToken(Member, "Laptop", permissions)
                )
        )
            .Value
            .Secret;

    private static Task<string> Planner(WebApplicationFactory<Program> site) =>
        Token(site, AccessTokenPermissions.ChangeWeekPlan);

    private static async Task<Recipe> Write(
        WebApplicationFactory<Program> site,
        string title,
        Guid? household = null
    ) =>
        (
            await Bus(site)
                .InvokeAsync<Result<Recipe>>(
                    new CreateRecipe(new Caller(Account, household ?? Household), title, [], [])
                )
        ).Value;

    private static async Task<WeekPlanView> Plan(WebApplicationFactory<Program> site) =>
        (await Bus(site).InvokeAsync<Result<WeekPlanView>>(new GetWeekPlan(Member, Monday))).Value;

    private static Task<McpAnswer> Commit(
        HttpClient client,
        string token,
        object[] meals,
        string? date = null
    ) => McpWire.CallAsync(client, token, "commit_week_plan", new { date = date ?? Day(2), meals });

    private static object Meal(string day, Guid recipe) =>
        new { day, recipeId = recipe.ToString() };

    [Test]
    public async Task Propose_is_listed_for_a_read_only_token_with_read_only_hints_and_saves_nothing()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Token(site, AccessTokenPermissions.ReadOnly);
        await Write(site, "Dal");

        var listed = await McpWire.PostAsync(client, $"Bearer {token}", "tools/list");
        var answer = await McpWire.CallAsync(
            client,
            token,
            "propose_week_plan",
            new { date = Day(3) }
        );

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "propose_week_plan");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("description").GetString()).Contains("commit_week_plan");
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(answer.Structured.GetProperty("week").GetString()).IsEqualTo(Day(0));
        var days = answer.Structured.GetProperty("days").EnumerateArray().ToList();
        await Assert.That(days.Count).IsEqualTo(7);
        await Assert
            .That(days[0].GetProperty("pick").GetProperty("title").GetString())
            .IsEqualTo("Dal");
        await Assert
            .That(
                days[1].TryGetProperty("pick", out var none) && none.ValueKind != JsonValueKind.Null
            )
            .IsFalse();
        await Assert.That(answer.Structured.GetProperty("leftOut").GetInt32()).IsEqualTo(0);
        await Assert
            .That(answer.Structured.GetProperty("limits").GetString())
            .Contains("recognises");
        await Assert.That(answer.Text).Contains("Dal").And.Contains("recognises");
        await Assert.That((await Plan(site)).Meals).IsEmpty();
    }

    [Test]
    public async Task Propose_without_days_skips_days_that_hold_a_meal_and_named_days_are_the_only_ones_filled()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);
        var dal = await Write(site, "Dal");
        await Write(site, "Chili");
        await Commit(client, token, [Meal(Day(1), dal.Id)]);

        var open = await McpWire.CallAsync(
            client,
            token,
            "propose_week_plan",
            new { date = Day(0) }
        );
        var named = await McpWire.CallAsync(
            client,
            token,
            "propose_week_plan",
            new { date = Day(0), days = new[] { Day(4), Day(5) } }
        );

        await Assert
            .That(
                open.Structured.GetProperty("days")
                    .EnumerateArray()
                    .Select(d => d.GetProperty("date").GetString()!)
            )
            .IsEquivalentTo([Day(0), Day(2), Day(3), Day(4), Day(5), Day(6)]);
        await Assert
            .That(
                named
                    .Structured.GetProperty("days")
                    .EnumerateArray()
                    .Select(d => d.GetProperty("date").GetString()!)
            )
            .IsEquivalentTo([Day(4), Day(5)]);
    }

    [Test]
    public async Task Propose_refuses_days_outside_the_week_or_before_today_and_dates_it_cannot_read()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Token(site, AccessTokenPermissions.ReadOnly);

        var outside = await McpWire.CallAsync(
            client,
            token,
            "propose_week_plan",
            new { date = Day(0), days = new[] { Day(8) } }
        );
        var past = await McpWire.CallAsync(
            client,
            token,
            "propose_week_plan",
            new { date = "2000-01-05", days = new[] { "2000-01-05" } }
        );
        var unreadable = await McpWire.CallAsync(
            client,
            token,
            "propose_week_plan",
            new { date = "soon" }
        );

        await Assert.That(outside.IsToolError).IsTrue();
        await Assert.That(past.IsToolError).IsTrue();
        await Assert.That(unreadable.IsToolError).IsTrue();
    }

    [Test]
    public async Task Commit_is_listed_for_a_planning_token_with_only_adding_hints()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);

        var listed = await McpWire.PostAsync(client, $"Bearer {token}", "tools/list");

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "commit_week_plan");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("description").GetString()).Contains("never moves");
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var input = tool.GetProperty("inputSchema").ToString();
        await Assert
            .That(input)
            .Contains("\"meals\"")
            .And.Contains("\"eaterIds\"")
            .And.Contains("\"scale\"");
    }

    [Test]
    public async Task A_read_only_or_shopping_only_token_that_calls_commit_anyway_is_refused_and_nothing_is_added()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var dal = await Write(site, "Dal");

        foreach (
            var permissions in new[]
            {
                AccessTokenPermissions.ReadOnly,
                AccessTokenPermissions.ChangeShoppingList,
            }
        )
        {
            var answer = await Commit(
                client,
                await Token(site, permissions),
                [Meal(Day(1), dal.Id)]
            );
            await Assert
                .That(answer.Message!.Value.GetProperty("error").GetProperty("code").GetInt32())
                .IsEqualTo(-32600);
        }

        await Assert.That((await Plan(site)).Meals).IsEmpty();
    }

    [Test]
    public async Task Commit_adds_the_meals_in_one_change_with_their_scale_eaters_and_note_and_answers_the_week()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);
        var dal = await Write(site, "Dal");
        var chili = await Write(site, "Chili");

        var answer = await Commit(
            client,
            token,
            [
                new
                {
                    day = Day(1),
                    recipeId = dal.Id.ToString(),
                    scale = "3/2",
                    eaterIds = new[] { Account.ToString() },
                    note = "guests",
                },
                Meal(Day(3), chili.Id),
            ]
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsTrue();
        await Assert.That(answer.Structured.GetProperty("meals").GetArrayLength()).IsEqualTo(2);
        await Assert
            .That(answer.Structured.GetProperty("meals")[0].GetProperty("title").GetString())
            .IsEqualTo("Dal");
        var meal = answer
            .Structured.GetProperty("week")
            .GetProperty("days")[1]
            .GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("scale").GetString()).IsEqualTo("3/2");
        await Assert.That(meal.GetProperty("note").GetString()).IsEqualTo("guests");
        await Assert.That(meal.TryGetProperty("foodConflicts", out _)).IsTrue();
        await Assert.That(answer.Text).Contains("Added 2 meal").And.Contains("Dal");
        var kept = await Plan(site);
        await Assert.That(kept.Meals.Count).IsEqualTo(2);
        await Assert.That(kept.Meals.Select(m => m.Title!)).IsEquivalentTo(["Dal", "Chili"]);
    }

    [Test]
    public async Task Commit_changes_nothing_and_names_each_refused_entry_when_any_cannot_be_added()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);
        var dal = await Write(site, "Dal");
        var theirs = await Write(site, "Theirs", Guid.NewGuid());
        var pie = await Write(site, "Pie");
        var stew = await Write(site, "Stew");

        var answer = await Commit(
            client,
            token,
            [
                Meal(Day(1), dal.Id),
                Meal(Day(2), theirs.Id),
                new
                {
                    day = Day(3),
                    recipeId = pie.Id.ToString(),
                    scale = "lots",
                },
                Meal(Day(9), Guid.NewGuid()),
                new
                {
                    day = Day(4),
                    recipeId = stew.Id.ToString(),
                    eaterIds = new[] { Guid.NewGuid().ToString() },
                },
            ]
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsFalse();
        var refused = answer.Structured.GetProperty("refused").EnumerateArray().ToList();
        await Assert
            .That(refused.Select(r => r.GetProperty("entry").GetInt32()))
            .IsEquivalentTo([2, 3, 4, 5]);
        await Assert.That(refused[0].GetProperty("reason").GetString()).Contains("no recipe");
        await Assert.That(refused[1].GetProperty("reason").GetString()).Contains("scale");
        await Assert.That(refused[2].GetProperty("reason").GetString()).Contains("not in the week");
        await Assert.That(refused[3].GetProperty("reason").GetString()).Contains("eater");
        await Assert.That(answer.Text).Contains("Nothing was added");
        await Assert.That((await Plan(site)).Meals).IsEmpty();
    }

    [Test]
    public async Task Commit_reads_nothing_it_cannot_parse_and_names_those_entries()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);
        var dal = await Write(site, "Dal");

        var answer = await Commit(
            client,
            token,
            [
                Meal(Day(1), dal.Id),
                new { day = "tomorrow", recipeId = dal.Id.ToString() },
                new { day = Day(2), recipeId = "dal" },
            ]
        );

        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsFalse();
        await Assert
            .That(
                answer
                    .Structured.GetProperty("refused")
                    .EnumerateArray()
                    .Select(r => r.GetProperty("entry").GetInt32())
            )
            .IsEquivalentTo([2, 3]);
        await Assert.That((await Plan(site)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_call_of_none_or_more_than_21_meals_or_a_recipe_twice_is_a_tool_error_and_adds_nothing()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);
        var dal = await Write(site, "Dal");
        var recipes = new List<Recipe>();
        for (var i = 0; i < 22; i++)
            recipes.Add(await Write(site, $"R{i}"));

        var none = await Commit(client, token, []);
        var tooMany = await Commit(
            client,
            token,
            [.. recipes.Select((r, i) => Meal(Day(i % 7), r.Id))]
        );
        var twice = await Commit(client, token, [Meal(Day(1), dal.Id), Meal(Day(2), dal.Id)]);
        var fits = await Commit(
            client,
            token,
            [.. recipes.Take(21).Select((r, i) => Meal(Day(i % 7), r.Id))]
        );

        await Assert.That(none.IsToolError).IsTrue().Because(none.Body);
        await Assert.That(tooMany.IsToolError).IsTrue().Because(tooMany.Body);
        await Assert.That(tooMany.Text).Contains("21");
        await Assert.That(twice.IsToolError).IsTrue().Because(twice.Body);
        await Assert.That(fits.IsToolError).IsFalse().Because(fits.Body);
        await Assert.That((await Plan(site)).Meals.Count).IsEqualTo(21);
    }

    [Test]
    public async Task Commit_adds_beside_existing_meals_and_never_moves_or_removes_one()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Planner(site);
        var dal = await Write(site, "Dal");
        var chili = await Write(site, "Chili");
        await Commit(client, token, [Meal(Day(1), dal.Id)]);
        var before = (await Plan(site)).Meals.Single().Meal;

        await Commit(client, token, [Meal(Day(1), chili.Id)]);

        var after = (await Plan(site)).Meals.OrderBy(m => m.Meal.Position).ToList();
        await Assert.That(after.Select(m => m.Title!)).IsEquivalentTo(["Dal", "Chili"]);
        await Assert.That(after[0].Meal.Id).IsEqualTo(before.Id);
        await Assert.That(after[0].Meal.Position).IsEqualTo(before.Position);
    }

    // The one member of every household.
    private sealed class OneMember(Guid accountId) : IHouseholdRepository
    {
        public Task<Domain.Households.Household?> FindAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<Domain.Households.Household?>(
                new Domain.Households.Household(
                    householdId,
                    "Test",
                    [new Member(accountId, "Sam", HouseholdRole.Owner)]
                )
            );

        public Task<bool> IsMemberAsync(
            Guid householdId,
            Guid account,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(true);

        public Task<IReadOnlyList<Domain.Households.Household>> ForAccountAsync(
            Guid account,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();
    }
}
