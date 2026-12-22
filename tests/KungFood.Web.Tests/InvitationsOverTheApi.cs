using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using HouseholdRole = KungFood.Domain.Households.HouseholdRole;

namespace KungFood.Web.Tests;

/// <summary>
/// The invitation endpoints a household's owners use, and nothing behind them (EdgeOnlySite). What an invitation does is tested on Postgres
/// in KungFood.Integration.Tests/Invitations, and the full journey over the real API there too.
/// </summary>
public class InvitationsOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Alex = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid InvitationId = Guid.NewGuid();
    private static readonly Guid OtherId = Guid.NewGuid();
    private static readonly DateTimeOffset Made = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Expires = Made.AddDays(7);
    private static readonly string Secret = new('t', 43);
    private static readonly string Root = $"/api/households/{Household}/invitations";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        site.AddMember(Alex, Household);
        return site;
    }

    [Test]
    [MethodDataSource(nameof(ListSignedOutRequests))]
    public async Task Every_invitation_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task Creating_an_invitation_is_a_201_that_shows_the_token_and_sends_the_caller()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<CreateInvitation>()
            .RespondWith(Result.Ok(new IssuedInvitation(CreateInvitation(), Secret)));

        var response = await site.CreateClient(Sam).PostAsync(Root, null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var text = await response.Content.ReadAsStringAsync();
        var body = JsonSerializer.Deserialize<JsonElement>(text);
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "token", "expiresAt"]);
        await Assert.That(body.GetProperty("id").GetGuid()).IsEqualTo(InvitationId);
        await Assert.That(body.GetProperty("token").GetString()).IsEqualTo(Secret);
        await Assert.That(body.GetProperty("expiresAt").GetDateTimeOffset()).IsEqualTo(Expires);
        await Assert.That(text.Split(Secret).Length).IsEqualTo(2);
        var sent = FindSent<CreateInvitation>(site).Single();
        await Assert.That(sent.Caller.AccountId).IsEqualTo(Sam);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
    }

    [Test]
    public async Task Listing_invitations_is_a_200_in_the_handlers_order_with_no_token()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<ListInvitations>(q => q.Caller.HouseholdId == Household)
            .RespondWith(
                Result.Ok<IReadOnlyList<Invitation>>([
                    CreateInvitation(),
                    CreateInvitation(OtherId),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var listed = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert.That(listed.Count).IsEqualTo(2);
        await Assert
            .That(listed[0].EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "createdBy", "createdAt", "expiresAt"]);
        await Assert.That(listed[0].GetProperty("id").GetGuid()).IsEqualTo(InvitationId);
        await Assert.That(listed[0].GetProperty("createdBy").GetGuid()).IsEqualTo(Sam);
        await Assert.That(listed[0].GetProperty("createdAt").GetDateTimeOffset()).IsEqualTo(Made);
        await Assert
            .That(listed[0].GetProperty("expiresAt").GetDateTimeOffset())
            .IsEqualTo(Expires);
        await Assert.That(listed[1].GetProperty("id").GetGuid()).IsEqualTo(OtherId);
    }

    [Test]
    public async Task Revoking_an_invitation_is_a_204_with_no_body_and_sends_the_route_invitation()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<RevokeInvitation>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{InvitationId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("");
        var sent = FindSent<RevokeInvitation>(site).Single();
        await Assert.That(sent.InvitationId).IsEqualTo(InvitationId);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
    }

    [Test]
    [MethodDataSource(nameof(ListOwnerEndpoints))]
    public async Task A_member_who_is_not_an_owner_is_a_403_with_its_problem(string endpoint)
    {
        using var site = CreateSite();
        StubEverything(site, Result.Fail(new NotAnOwner()));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 403, "owner-only");
    }

    [Test]
    public async Task An_invitation_the_household_does_not_have_open_is_a_404_with_its_problem()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<RevokeInvitation>()
            .RespondWith(Result.Fail(new NoSuchInvitation()));

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{InvitationId}");

        await AssertProblem(response, 404, "no-such-invitation");
    }

    [Test]
    public async Task A_household_the_handler_cannot_find_is_a_404_with_its_problem()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<CreateInvitation>()
            .RespondWith(Result.Fail<IssuedInvitation>(new NoSuchHousehold()));

        var response = await site.CreateClient(Sam).PostAsync(Root, null);

        await AssertProblem(response, 404, "no-such-household");
    }

    [Test]
    [MethodDataSource(nameof(ListOwnerEndpoints))]
    public async Task Every_household_invitation_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_invitations(
        string endpoint
    )
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert
            .That(((Wolverine.Envelope)site.Bus.Invoked.Single()).Message)
            .IsTypeOf<ResolveCaller>();
    }

    [Test]
    public async Task Accepting_an_invitation_is_a_200_of_the_household_with_the_accepters_role_and_sends_the_token()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<AcceptInvitation>(c => c.AccountId == Alex)
            .RespondWith(
                Result.Ok(
                    new Household(
                        Household,
                        "Sam's household",
                        [
                            new Member(Sam, "Sam", HouseholdRole.Owner),
                            new Member(Alex, "Alex", HouseholdRole.Member),
                        ]
                    )
                )
            );

        var response = await site.CreateClient(Alex)
            .PostAsJsonAsync("/api/invitations/accept", new InvitationToken(Secret));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{Household}}","name":"Sam's household","role":"Member","members":[{"accountId":"{{Sam}}","displayName":"Sam","role":"Owner"},{"accountId":"{{Alex}}","displayName":"Alex","role":"Member"}],"suspended":false}"""
            );
        await Assert.That(FindSent<AcceptInvitation>(site).Single().Token).IsEqualTo(Secret);
    }

    [Test]
    public async Task A_token_the_handler_cannot_use_is_a_404_with_its_problem()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<AcceptInvitation>()
            .RespondWith(Result.Fail<Household>(new InvitationNotUsable()));

        var response = await site.CreateClient(Alex)
            .PostAsJsonAsync("/api/invitations/accept", new InvitationToken("nonsense"));

        await AssertProblem(response, 404, "invitation-not-usable");
    }

    [Test]
    public async Task A_request_with_no_token_sends_no_token()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<AcceptInvitation>()
            .RespondWith(Result.Fail<Household>(new InvitationNotUsable()));

        var response = await site.CreateClient(Alex)
            .PostAsJsonAsync("/api/invitations/accept", new InvitationToken(null));

        await AssertProblem(response, 404, "invitation-not-usable");
        await Assert.That(FindSent<AcceptInvitation>(site).Single().Token).IsNull();
        await Assert.That(FindSent<AcceptInvitation>(site).Single().AccountId).IsEqualTo(Alex);
    }

    public static IEnumerable<string> ListOwnerEndpoints() => ["Create", "List", "Revoke"];

    private static Invitation CreateInvitation(Guid? id = null) =>
        new(id ?? InvitationId, Household, Sam, Made, Expires);

    private static void StubEverything(EdgeOnlySite site, Result failure)
    {
        site.Bus.WhenInvokedMessageOf<CreateInvitation>()
            .RespondWith(Result.Fail<IssuedInvitation>(failure.Errors));
        site.Bus.WhenInvokedMessageOf<ListInvitations>()
            .RespondWith(Result.Fail<IReadOnlyList<Invitation>>(failure.Errors));
        site.Bus.WhenInvokedMessageOf<RevokeInvitation>().RespondWith(failure);
    }

    private static IEnumerable<T> FindSent<T>(EdgeOnlySite site) =>
        site.Bus.Invoked.OfType<Wolverine.Envelope>().Select(e => e.Message).OfType<T>();

    private static async Task AssertProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    public static IEnumerable<string> ListSignedOutRequests() =>
        ["Create", "List", "Revoke", "Accept"];

    private static HttpRequestMessage BuildRequest(string endpoint) =>
        endpoint switch
        {
            "Create" => new HttpRequestMessage(HttpMethod.Post, Root),
            "List" => new HttpRequestMessage(HttpMethod.Get, Root),
            "Accept" => new HttpRequestMessage(HttpMethod.Post, "/api/invitations/accept")
            {
                Content = JsonContent.Create(new { token = "x" }),
            },
            "Revoke" => new HttpRequestMessage(HttpMethod.Delete, $"{Root}/{InvitationId}"),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
}
