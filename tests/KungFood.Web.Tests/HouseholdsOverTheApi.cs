using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Domain.Households;

namespace KungFood.Web.Tests;

/// <summary>
/// The household endpoints and nothing behind them (EdgeOnlySite). What a household is and who may act in it is tested on Postgres in
/// KungFood.Integration.Tests/Households.
/// </summary>
public class HouseholdsOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Alex = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();

    private static readonly Household Samsons = new(
        Household,
        "Sam's household",
        [
            new Member(Sam, "Sam", HouseholdRole.Owner),
            new Member(Alex, "Alex", HouseholdRole.Member),
        ]
    );

    private static EdgeOnlySite Site()
    {
        var site = new EdgeOnlySite();
        site.Member(Sam, Household);
        site.Member(Alex, Household);
        return site;
    }

    private static IEnumerable<T> Sent<T>(EdgeOnlySite site) =>
        site.Bus.Invoked.OfType<Wolverine.Envelope>().Select(e => e.Message).OfType<T>();

    [Test]
    public async Task Listing_households_is_a_200_of_each_with_the_callers_role_and_its_members()
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<ListHouseholds>(q => q.AccountId == Alex)
            .RespondWith(Result.Ok<IReadOnlyList<Household>>([Samsons]));

        var response = await site.Client(Alex).GetAsync("/api/households");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var listed = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert.That(listed.Count).IsEqualTo(1);
        await Assert
            .That(listed[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "name", "role", "members", "suspended"]);
        await Assert.That(listed[0].GetProperty("id").GetGuid()).IsEqualTo(Household);
        await Assert.That(listed[0].GetProperty("name").GetString()).IsEqualTo("Sam's household");
        await Assert.That(listed[0].GetProperty("role").GetString()).IsEqualTo("Member");
        var members = listed[0].GetProperty("members").EnumerateArray().ToList();
        await Assert
            .That(members[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["accountId", "displayName", "role"]);
        await Assert.That(members[0].GetProperty("accountId").GetGuid()).IsEqualTo(Sam);
        await Assert.That(members[0].GetProperty("displayName").GetString()).IsEqualTo("Sam");
        await Assert.That(members[0].GetProperty("role").GetString()).IsEqualTo("Owner");
        await Assert.That(members[1].GetProperty("accountId").GetGuid()).IsEqualTo(Alex);
        await Assert.That(members[1].GetProperty("role").GetString()).IsEqualTo("Member");
    }

    [Test]
    public async Task Starting_a_household_for_an_account_with_none_answers_the_households_the_account_has()
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<StartHouseholdIfNone>(q => q.AccountId == Alex)
            .RespondWith(Result.Ok<IReadOnlyList<Household>>([Samsons]));

        var response = await site.Client(Alex).PostAsync("/api/households", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var listed = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(listed.Select(h => h.GetProperty("id").GetGuid()))
            .IsEquivalentTo([Household]);
        await Assert
            .That(Sent<StartHouseholdIfNone>(site))
            .IsEquivalentTo([new StartHouseholdIfNone(Alex)]);
    }

    [Test]
    public async Task Starting_a_household_when_nobody_is_signed_in_is_a_401()
    {
        using var site = Site();

        var response = await site.Client().PostAsync("/api/households", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(Sent<StartHouseholdIfNone>(site)).IsEmpty();
    }

    [Test]
    public async Task Reading_a_household_is_a_200_of_it_for_the_member_who_asked()
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<GetHousehold>(q =>
                q.Caller.AccountId == Sam && q.Caller.HouseholdId == Household
            )
            .RespondWith(Result.Ok(Samsons));

        var response = await site.Client(Sam).GetAsync($"/api/households/{Household}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{Household}}","name":"Sam's household","role":"Owner","members":[{"accountId":"{{Sam}}","displayName":"Sam","role":"Owner"},{"accountId":"{{Alex}}","displayName":"Alex","role":"Member"}],"suspended":false}"""
            );
        await Assert.That(Sent<GetHousehold>(site).Count()).IsEqualTo(1);
    }

    [Test]
    [Arguments("List")]
    [Arguments("Get")]
    public async Task Every_household_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = Site();

        var response = await site.Client().GetAsync(Path(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task A_household_that_does_not_exist_is_the_same_answer_as_one_the_account_is_not_in()
    {
        using var site = Site();

        var notAMember = await site.Client(Stranger).GetAsync($"/api/households/{Household}");
        var noSuchHousehold = await site.Client(Sam).GetAsync($"/api/households/{Guid.NewGuid()}");

        await Assert.That(notAMember.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(notAMember.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await notAMember.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(await ProblemOf(noSuchHousehold)).IsEqualTo(Fields(problem));
        await Assert.That(Sent<GetHousehold>(site)).IsEmpty();
    }

    [Test]
    [Arguments("List")]
    [Arguments("Get")]
    public async Task A_household_the_handler_cannot_find_is_the_same_404_as_a_non_member(
        string endpoint
    )
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<ListHouseholds>()
            .RespondWith(Result.Fail<IReadOnlyList<Household>>(new NoSuchHousehold()));
        site.Bus.WhenInvokedMessageOf<GetHousehold>()
            .RespondWith(Result.Fail<Household>(new NoSuchHousehold()));
        var notAMember = await site.Client(Stranger).GetAsync($"/api/households/{Household}");

        var response = await site.Client(Sam).GetAsync(Path(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(await ProblemOf(response))
            .IsEqualTo(Fields(await notAMember.Content.ReadFromJsonAsync<JsonElement>()));
    }

    [Test]
    public async Task A_member_of_a_suspended_household_is_a_403_with_its_problem_and_a_non_member_is_still_the_404_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        site.Suspended(Sam, Household);

        var member = await site.Client(Sam).GetAsync($"/api/households/{Household}");
        var stranger = await site.Client(Stranger).GetAsync($"/api/households/{Household}");

        await Assert.That(member.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .That(member.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await member.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:household-suspended");
        await Assert
            .That(problem.GetProperty("title").GetString())
            .IsEqualTo("This household is suspended by the server's admin.");
        await Assert.That(stranger.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(Sent<GetHousehold>(site)).IsEmpty();
    }

    private static string Path(string endpoint) =>
        endpoint == "List" ? "/api/households" : $"/api/households/{Household}";

    private static async Task<string> ProblemOf(HttpResponseMessage response) =>
        Fields(await response.Content.ReadFromJsonAsync<JsonElement>());

    private static string Fields(JsonElement problem) =>
        string.Join(
            "|",
            new[] { "type", "title", "status", "detail" }.Select(n =>
                problem.GetProperty(n).ToString()
            )
        );
}
