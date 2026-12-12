using System.Text.Json;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Shopping;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;
using KungFood.Domain.Shopping;
using KungFood.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Web.Tests;

// /mcp driven as a client would: the one tool that changes data, and who may see and use it.
public class McpChangingTheShoppingListOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Caller Member = new(Account, Household);

    private static WebApplicationFactory<Program> Site() => new BuiltSite();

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

    private static Task<string> Changing(WebApplicationFactory<Program> site) =>
        Token(site, AccessTokenPermissions.ChangeShoppingList);

    private static async Task<ShoppingListView> List(WebApplicationFactory<Program> site) =>
        (await Bus(site).InvokeAsync<Result<ShoppingListView>>(new GetShoppingList(Member))).Value;

    private static IReadOnlyList<ShoppingItem> Items(ShoppingListView list) =>
        [.. list.Aisles.SelectMany(a => a.Items).Select(i => i.Item)];

    private static Task<McpAnswer> Update(
        HttpClient client,
        string token,
        object[] changes,
        bool? confirm = null
    ) =>
        McpWire.CallAsync(
            client,
            token,
            "update_shopping_list",
            confirm is null ? new { changes } : new { changes, confirm }
        );

    private static object Add(string text) => new { action = "add", text };

    private static object Act(string action, Guid id) => new { action, id = id.ToString() };

    private static readonly string[] Reading =
    [
        "get_recipe",
        "get_shopping_list",
        "get_week_plan",
        "propose_week_plan",
        "search_recipes",
    ];

    private static string[] Names(McpAnswer a) =>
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
        using var site = Site();
        using var client = site.CreateClient();
        var readOnly = await Token(site, AccessTokenPermissions.ReadOnly);
        var shopping = await Changing(site);
        var plan = await Token(site, AccessTokenPermissions.ChangeWeekPlan);
        var both = await Token(
            site,
            AccessTokenPermissions.ChangeShoppingList | AccessTokenPermissions.ChangeWeekPlan
        );

        var seen = new Dictionary<string, string[]>();
        foreach (
            var (name, token) in new[]
            {
                ("ro", readOnly),
                ("shop", shopping),
                ("plan", plan),
                ("both", both),
            }
        )
            seen[name] = Names(await McpWire.PostAsync(client, $"Bearer {token}", "tools/list"));

        await Assert.That(seen["ro"]).IsEquivalentTo(Reading);
        await Assert.That(seen["shop"]).IsEquivalentTo([.. Reading, "update_shopping_list"]);
        await Assert.That(seen["plan"]).IsEquivalentTo([.. Reading, "commit_week_plan"]);
        await Assert
            .That(seen["both"])
            .IsEquivalentTo([.. Reading, "commit_week_plan", "update_shopping_list"]);
    }

    [Test]
    public async Task The_shopping_tool_has_the_destructive_hint_and_its_inputs()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var changing = await Changing(site);

        var seenByChanging = await McpWire.PostAsync(client, $"Bearer {changing}", "tools/list");

        var tool = seenByChanging
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "update_shopping_list");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("title").GetString()).IsNotEmpty();
        await Assert.That(tool.GetProperty("description").GetString()!.Length).IsGreaterThan(80);
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var action = tool.GetProperty("inputSchema").ToString();
        await Assert.That(action).Contains("\"changes\"");
        await Assert.That(action).Contains("\"confirm\"");
        await Assert.That(action).Contains("\"uncheck\"");
    }

    [Test]
    public async Task A_token_that_may_only_change_the_meal_plan_cannot_call_the_shopping_tool()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var plan = await Token(site, AccessTokenPermissions.ChangeWeekPlan);

        var answer = await Update(client, plan, [Add("oat milk")]);

        await Assert
            .That(answer.Message!.Value.GetProperty("error").GetProperty("code").GetInt32())
            .IsEqualTo(-32600);
        await Assert.That(Items(await List(site))).IsEmpty();
    }

    [Test]
    public async Task A_read_only_token_that_calls_the_tool_anyway_is_refused_and_nothing_changes()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var readOnly = await Token(site, AccessTokenPermissions.ReadOnly);

        var answer = await Update(client, readOnly, [Add("oat milk")]);

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(Items(await List(site))).IsEmpty();
    }

    [Test]
    public async Task Add_goes_through_the_apps_command_and_answers_what_each_entry_became_and_the_list_as_it_stands()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Changing(site);

        var answer = await Update(client, token, [Add("2 litres oat milk"), Add("oat milk")]);

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var results = answer.Structured.GetProperty("results").EnumerateArray().ToList();
        await Assert.That(results[0].GetProperty("result").GetString()).IsEqualTo("added");
        await Assert.That(results[1].GetProperty("result").GetString()).IsEqualTo("joined");
        await Assert
            .That(results[0].GetProperty("item").GetProperty("id").GetGuid())
            .IsEqualTo(results[1].GetProperty("item").GetProperty("id").GetGuid());
        await Assert.That(answer.Structured.GetProperty("changed").GetBoolean()).IsTrue();
        await Assert
            .That(answer.Structured.GetProperty("list").GetProperty("itemCount").GetInt32())
            .IsEqualTo(1);
        await Assert.That(answer.Text).Contains("Oat milk");
        var kept = Items(await List(site)).Single();
        await Assert.That(kept.FoodId).IsEqualTo("oat-milk");
        await Assert.That(kept.Contributions.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Check_and_uncheck_by_the_id_the_list_gave_and_the_list_reading_shows_each_id()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Changing(site);
        await Update(client, token, [Add("oat milk")]);
        var id = Items(await List(site)).Single().Id;

        var read = await McpWire.CallAsync(client, token, "get_shopping_list");
        var checkedOff = await Update(client, token, [Act("check", id)]);
        var afterCheck = Items(await List(site)).Single().Checked;
        var unchecked_ = await Update(client, token, [Act("uncheck", id)]);

        await Assert.That(read.Text).Contains(id.ToString());
        await Assert
            .That(checkedOff.Structured.GetProperty("results")[0].GetProperty("result").GetString())
            .IsEqualTo("checked");
        await Assert
            .That(unchecked_.Structured.GetProperty("results")[0].GetProperty("result").GetString())
            .IsEqualTo("unchecked");
        await Assert.That(afterCheck).IsTrue();
        await Assert.That(Items(await List(site)).Single().Checked).IsFalse();
    }

    [Test]
    public async Task One_refused_entry_does_not_stop_the_others_and_says_why()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Changing(site);

        var answer = await Update(
            client,
            token,
            [
                Add("  "),
                Act("check", Guid.NewGuid()),
                new { action = "check", id = "nope" },
                Add("lemons"),
            ]
        );

        var results = answer.Structured.GetProperty("results").EnumerateArray().ToList();
        await Assert
            .That(results.Select(r => r.GetProperty("result").GetString()!))
            .IsEquivalentTo(["refused", "refused", "refused", "added"]);
        await Assert.That(results[1].GetProperty("message").GetString()).Contains("no item");
        await Assert.That(results[2].GetProperty("message").GetString()).Contains("not an item id");
        await Assert.That(Items(await List(site)).Single().FoodId).IsEqualTo("lemon");
    }

    [Test]
    public async Task Remove_without_confirm_changes_nothing_and_names_the_item_and_with_confirm_removes_it()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Changing(site);
        await Update(client, token, [Add("oat milk")]);
        var id = Items(await List(site)).Single().Id;

        var held = await Update(client, token, [Add("lemons"), Act("remove", id)]);
        var stillThere = Items(await List(site)).Select(i => i.FoodId!).ToList();
        var done = await Update(client, token, [Act("remove", id), Add("lemons")], confirm: true);

        await Assert.That(held.IsToolError).IsFalse();
        await Assert.That(held.Structured.GetProperty("needsConfirmation").GetBoolean()).IsTrue();
        await Assert.That(held.Structured.GetProperty("changed").GetBoolean()).IsFalse();
        await Assert
            .That(held.Structured.GetProperty("wouldRemove")[0].GetProperty("id").GetGuid())
            .IsEqualTo(id);
        await Assert.That(held.Text).Contains("Oat milk").And.Contains("confirm");
        await Assert.That(stillThere).IsEquivalentTo(["oat-milk"]);
        await Assert
            .That(done.Structured.GetProperty("results")[0].GetProperty("result").GetString())
            .IsEqualTo("removed");
        await Assert.That(Items(await List(site)).Select(i => i.FoodId!)).IsEquivalentTo(["lemon"]);
    }

    [Test]
    public async Task A_call_of_more_than_fifty_entries_or_none_is_a_tool_error_and_changes_nothing()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Changing(site);

        var tooMany = await Update(
            client,
            token,
            [.. Enumerable.Range(0, 51).Select(i => Add($"thing {i}"))]
        );
        var none = await Update(client, token, []);

        await Assert.That(tooMany.IsToolError).IsTrue().Because(tooMany.Body);
        await Assert.That(none.IsToolError).IsTrue().Because(none.Body);
        await Assert.That(tooMany.Text).Contains("50");
        await Assert.That(Items(await List(site))).IsEmpty();
    }

    [Test]
    public async Task The_token_acts_only_in_its_own_household()
    {
        using var site = Site();
        using var client = site.CreateClient();
        var token = await Changing(site);
        var theirs = new Caller(Guid.NewGuid(), Guid.NewGuid());
        await Bus(site)
            .InvokeAsync<Result<ShoppingListView>>(new AddShoppingItem(theirs, "caviar"));
        var theirItem = (
            await Bus(site).InvokeAsync<Result<ShoppingListView>>(new GetShoppingList(theirs))
        )
            .Value.Aisles.SelectMany(a => a.Items)
            .Single()
            .Item.Id;

        var answer = await Update(client, token, [Act("remove", theirItem)], confirm: true);

        await Assert
            .That(answer.Structured.GetProperty("results")[0].GetProperty("result").GetString())
            .IsEqualTo("refused");
        await Assert
            .That(
                (await Bus(site).InvokeAsync<Result<ShoppingListView>>(new GetShoppingList(theirs)))
                    .Value.Aisles.SelectMany(a => a.Items)
                    .Count()
            )
            .IsEqualTo(1);
    }
}
