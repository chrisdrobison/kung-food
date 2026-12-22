using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Cookbooks;
using KungFood.Domain.CookbookActivity;

namespace KungFood.Web.Tests;

/// <summary>
/// The activity endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the activity
/// holds and what is new is tested in KungFood.Specs and on Postgres, in KungFood.Integration.Tests/CookbookActivity.
/// </summary>
public class CookbookActivityOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid CookbookId = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}/cookbook-activity";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        return site;
    }

    private static CookbookActivityEntryView CreateEntry(
        CookbookActivityKind kind,
        bool isNew,
        string? person = "Ana",
        string? household = "The Smiths",
        string? comment = null
    ) =>
        new(
            new CookbookHappening(kind, RecipeId, "Leek pie", Sam, Household, Day, comment),
            person,
            household,
            isNew
        );

    [Test]
    public async Task Counting_what_is_new_is_a_200_with_one_item_for_each_cookbook_zero_included()
    {
        using var site = CreateSite();
        var other = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<CountNewCookbookActivity>(q =>
                q.Caller.HouseholdId == Household && q.Caller.AccountId == Sam
            )
            .RespondWith<IReadOnlyList<CookbookActivityCount>>([
                new CookbookActivityCount(CookbookId, 3),
                new CookbookActivityCount(other, 0),
            ]);

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(items[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["cookbookId", "newCount"]);
        await Assert.That(items[0].GetProperty("cookbookId").GetGuid()).IsEqualTo(CookbookId);
        await Assert.That(items[0].GetProperty("newCount").GetInt32()).IsEqualTo(3);
        await Assert.That(items[1].GetProperty("newCount").GetInt32()).IsEqualTo(0);
    }

    [Test]
    public async Task Reading_the_activity_is_a_200_of_its_entries_where_a_name_that_is_gone_is_left_out()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetCookbookActivity>(q =>
                q.Caller.HouseholdId == Household && q.CookbookId == CookbookId
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<CookbookActivityEntryView>>([
                    CreateEntry(CookbookActivityKind.Commented, true, comment: "Needs salt."),
                    CreateEntry(CookbookActivityKind.Changed, false, null, null),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{CookbookId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var entries = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("entries")
            .EnumerateArray()
            .ToList();
        await Assert
            .That(entries[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "kind",
                "recipeId",
                "recipeTitle",
                "at",
                "isNew",
                "personName",
                "householdName",
                "comment",
            ]);
        await Assert
            .That(entries[1].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["kind", "recipeId", "recipeTitle", "at", "isNew"]);
        await Assert.That(entries[0].GetProperty("kind").GetString()).IsEqualTo("Commented");
        await Assert.That(entries[0].GetProperty("isNew").GetBoolean()).IsTrue();
        await Assert.That(entries[0].GetProperty("at").GetDateTimeOffset()).IsEqualTo(Day);
        await Assert.That(entries[1].GetProperty("kind").GetString()).IsEqualTo("Changed");
    }

    [Test]
    public async Task Marking_the_activity_seen_sends_the_time_on_and_is_a_204()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<MarkCookbookActivitySeen>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.CookbookId == CookbookId
                && c.Through == Day
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/{CookbookId}/seen", new { through = Day });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    [Arguments("GetCookbookActivity")]
    [Arguments("MarkCookbookActivitySeen")]
    public async Task A_cookbook_the_household_neither_has_nor_reads_is_the_no_such_cookbook_problem(
        string endpoint
    )
    {
        using var site = CreateSite();
        HttpResponseMessage response;
        if (endpoint == "GetCookbookActivity")
        {
            site.Bus.WhenInvokedMessageOf<GetCookbookActivity>()
                .RespondWith(
                    Result.Fail<IReadOnlyList<CookbookActivityEntryView>>(new NoSuchCookbook())
                );
            response = await site.CreateClient(Sam).GetAsync($"{Root}/{CookbookId}");
        }
        else
        {
            site.Bus.WhenInvokedMessageOf<MarkCookbookActivitySeen>()
                .RespondWith(Result.Fail(new NoSuchCookbook()));
            response = await site.CreateClient(Sam)
                .PutAsJsonAsync($"{Root}/{CookbookId}/seen", new { through = Day });
        }

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-cookbook");
    }
}
