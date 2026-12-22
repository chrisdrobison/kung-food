using FluentResults;
using KungFood.Application.Shopping;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Shopping;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool that changes the shopping list, with nothing behind it: each answer a handler can give is stubbed at the bus (EdgeOnlySite).
/// What a change does to the list is tested on Postgres, in KungFood.Integration.Tests/Shopping. Who is offered the tool is in
/// McpSavingARecipeOverTheApi.
/// </summary>
public class McpChangingTheShoppingListOverTheApi
{
    private static ShoppingItem CreateItem(string text, bool isChecked = false) =>
        new(Guid.NewGuid(), null, text, isChecked, McpRecipeFixtures.Day, []);

    private static ShoppingListView CreateShoppingListView(params ShoppingItem[] items) =>
        new(
            [
                new ShoppingAisle(
                    null,
                    [
                        .. items.Select(i => new ShoppingItemView(
                            i,
                            new Kitchen.ShoppingAmount([], false)
                        )),
                    ]
                ),
            ],
            1
        );

    private static ShoppingChangeOutcome CreateOutcome(
        ShoppingChangeKind kind,
        ShoppingChangeStatus status,
        ShoppingItem? item = null,
        string? text = null,
        string? id = null
    ) => new(new ShoppingChange(kind, text, id), status, item);

    private static ShoppingListUpdate CreateListUpdate(
        ShoppingListView list,
        params ShoppingChangeOutcome[] outcomes
    ) => new(true, outcomes, [], list);

    private static Task<McpAnswer> CallUpdateToolAsync(
        McpSite site,
        string token,
        object[] changes,
        bool? confirm = null
    ) =>
        site.CallAsync(
            token,
            "update_shopping_list",
            confirm is null ? new { changes } : new { changes, confirm }
        );

    private static object BuildAddEntry(string text) => new { action = "add", text };

    private static object BuildItemEntry(string action, Guid id) =>
        new { action, id = id.ToString() };

    [Test]
    public async Task The_shopping_tool_has_the_destructive_hint_and_its_inputs()
    {
        using var site = new McpSite();
        var changing = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);

        var seenByChanging = await site.ListToolsAsync(changing);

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
        var input = tool.GetProperty("inputSchema").ToString();
        await Assert.That(input).Contains("\"changes\"");
        await Assert.That(input).Contains("\"confirm\"");
        await Assert.That(input).Contains("\"uncheck\"");
    }

    [Test]
    [Arguments(AccessTokenPermissions.ChangeWeekPlan)]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    public async Task A_token_without_the_shopping_permission_that_calls_the_tool_anyway_is_refused_and_nothing_is_sent(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var answer = await CallUpdateToolAsync(site, token, [BuildAddEntry("oat milk")]);

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<UpdateShoppingList>()).IsEmpty();
    }

    [Test]
    public async Task The_entries_are_sent_in_order_as_the_apps_changes_with_the_confirmation_as_given()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        var milk = CreateItem("Oat milk");
        site.Answer<UpdateShoppingList>(Result.Ok(CreateListUpdate(CreateShoppingListView(milk))));
        var one = Guid.NewGuid();
        var two = Guid.NewGuid();
        var three = Guid.NewGuid();

        await CallUpdateToolAsync(
            site,
            token,
            [
                BuildAddEntry("2 litres oat milk"),
                BuildItemEntry("check", one),
                BuildItemEntry("uncheck", two),
                BuildItemEntry("remove", three),
            ],
            confirm: true
        );
        await CallUpdateToolAsync(site, token, [BuildAddEntry("lemons")]);

        var sent = site.FindSent<UpdateShoppingList>();
        await Assert.That(sent.All(s => s.Caller.HouseholdId == site.Household)).IsTrue();
        await Assert.That(sent[0].Confirm).IsTrue();
        await Assert
            .That(sent[0].Changes.Select(c => (c.Kind, c.Text, c.ItemId)))
            .IsEquivalentTo(
                [
                    (ShoppingChangeKind.Add, "2 litres oat milk", (string?)null),
                    (ShoppingChangeKind.Check, null, one.ToString()),
                    (ShoppingChangeKind.Uncheck, null, two.ToString()),
                    (ShoppingChangeKind.Remove, null, three.ToString()),
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(sent[1].Confirm).IsFalse();
    }

    [Test]
    public async Task What_each_entry_became_is_answered_with_the_list_as_it_now_stands()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        var milk = CreateItem("Oat milk");
        var lemons = CreateItem("lemons", isChecked: true);
        site.Answer<UpdateShoppingList>(
            Result.Ok(
                CreateListUpdate(
                    CreateShoppingListView(milk, lemons),
                    CreateOutcome(
                        ShoppingChangeKind.Add,
                        ShoppingChangeStatus.Added,
                        milk,
                        "2 litres oat milk"
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Add,
                        ShoppingChangeStatus.AddedToExisting,
                        milk,
                        "oat milk"
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Check,
                        ShoppingChangeStatus.Checked,
                        lemons,
                        id: "x"
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Uncheck,
                        ShoppingChangeStatus.Unchecked,
                        lemons,
                        id: "x"
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Remove,
                        ShoppingChangeStatus.Removed,
                        lemons,
                        id: "x"
                    )
                )
            )
        );

        var answer = await CallUpdateToolAsync(
            site,
            token,
            [BuildAddEntry("2 litres oat milk"), BuildAddEntry("oat milk")]
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var results = answer.Structured.GetProperty("results").EnumerateArray().ToList();
        await Assert
            .That(results.Select(r => r.GetProperty("result").GetString()!))
            .IsEquivalentTo(
                ["added", "joined", "checked", "unchecked", "removed"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert
            .That(results.Select(r => r.GetProperty("action").GetString()!))
            .IsEquivalentTo(
                ["add", "add", "check", "uncheck", "remove"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert
            .That(results[0].GetProperty("item").GetProperty("id").GetGuid())
            .IsEqualTo(milk.Id);
        await Assert.That(answer.Structured.GetProperty("changed").GetBoolean()).IsTrue();
        await Assert
            .That(answer.Structured.GetProperty("needsConfirmation").GetBoolean())
            .IsFalse();
        await Assert
            .That(answer.Structured.GetProperty("list").GetProperty("itemCount").GetInt32())
            .IsEqualTo(2);
        await Assert.That(answer.Text).Contains("Oat milk");
    }

    [Test]
    public async Task A_refused_entry_says_why_and_does_not_hide_the_others()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        var lemons = CreateItem("lemons");
        var missing = Guid.NewGuid();
        site.Answer<UpdateShoppingList>(
            Result.Ok(
                CreateListUpdate(
                    CreateShoppingListView(lemons),
                    CreateOutcome(
                        ShoppingChangeKind.Add,
                        ShoppingChangeStatus.TextMissing,
                        text: "  "
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Check,
                        ShoppingChangeStatus.NoSuchItem,
                        id: missing.ToString()
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Check,
                        ShoppingChangeStatus.ItemIdInvalid,
                        id: "nope"
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Add,
                        ShoppingChangeStatus.TextTooLong,
                        text: "x"
                    ),
                    CreateOutcome(
                        ShoppingChangeKind.Add,
                        ShoppingChangeStatus.Added,
                        lemons,
                        "lemons"
                    )
                )
            )
        );

        var answer = await CallUpdateToolAsync(site, token, [BuildAddEntry("  ")]);

        var results = answer.Structured.GetProperty("results").EnumerateArray().ToList();
        await Assert
            .That(results.Select(r => r.GetProperty("result").GetString()!))
            .IsEquivalentTo(
                ["refused", "refused", "refused", "refused", "added"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(results[0].GetProperty("message").GetString()).Contains("no text");
        await Assert.That(results[1].GetProperty("message").GetString()).Contains("no item");
        await Assert
            .That(results[1].GetProperty("message").GetString())
            .Contains(missing.ToString());
        await Assert.That(results[2].GetProperty("message").GetString()).Contains("not an item id");
        await Assert.That(results[3].GetProperty("message").GetString()).Contains("longer than");
        await Assert.That(answer.Structured.GetProperty("changed").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task A_batch_held_for_confirmation_changes_nothing_and_names_the_item_it_would_remove()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        var milk = CreateItem("Oat milk");
        site.Answer<UpdateShoppingList>(
            Result.Ok(
                new ShoppingListUpdate(
                    false,
                    [
                        CreateOutcome(
                            ShoppingChangeKind.Add,
                            ShoppingChangeStatus.Added,
                            text: "lemons"
                        ),
                        CreateOutcome(
                            ShoppingChangeKind.Remove,
                            ShoppingChangeStatus.Removed,
                            milk
                        ),
                    ],
                    [milk],
                    CreateShoppingListView(milk)
                )
            )
        );

        var held = await CallUpdateToolAsync(
            site,
            token,
            [BuildAddEntry("lemons"), BuildItemEntry("remove", milk.Id)]
        );

        await Assert.That(held.IsToolError).IsFalse();
        await Assert.That(held.Structured.GetProperty("needsConfirmation").GetBoolean()).IsTrue();
        await Assert.That(held.Structured.GetProperty("changed").GetBoolean()).IsFalse();
        await Assert
            .That(held.Structured.GetProperty("wouldRemove")[0].GetProperty("id").GetGuid())
            .IsEqualTo(milk.Id);
        await Assert.That(held.Text).Contains("Oat milk").And.Contains("confirm");
        await Assert.That(site.FindSent<UpdateShoppingList>().Single().Confirm).IsFalse();
    }

    [Test]
    public async Task A_batch_of_none_or_too_many_entries_is_a_tool_error_that_names_the_limit()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        site.Answer<UpdateShoppingList>(
            Result.Fail<ShoppingListUpdate>(new ShoppingBatchSizeInvalid())
        );

        var tooMany = await CallUpdateToolAsync(
            site,
            token,
            [.. Enumerable.Range(0, 51).Select(i => BuildAddEntry($"thing {i}"))]
        );
        var none = await CallUpdateToolAsync(site, token, []);

        await Assert.That(tooMany.IsToolError).IsTrue().Because(tooMany.Body);
        await Assert.That(none.IsToolError).IsTrue().Because(none.Body);
        await Assert.That(tooMany.Text).Contains("50");
        await Assert.That(site.FindSent<UpdateShoppingList>().Count).IsEqualTo(2);
        await Assert.That(site.FindSent<UpdateShoppingList>()[0].Changes.Count).IsEqualTo(51);
        await Assert.That(site.FindSent<UpdateShoppingList>()[1].Changes).IsEmpty();
    }

    [Test]
    public async Task Any_other_refusal_is_a_tool_error_with_its_own_words()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);
        site.Answer<UpdateShoppingList>(
            Result.Fail<ShoppingListUpdate>("the list could not be changed")
        );

        var answer = await CallUpdateToolAsync(site, token, [BuildAddEntry("lemons")]);

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("the list could not be changed");
    }
}
