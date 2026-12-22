using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;

namespace KungFood.Web.Tests;

/// <summary>
/// Changing who owns a household and nothing behind it (EdgeOnlySite). The rules are in KungFood.Specs/Rules/Households and the use cases
/// on Postgres in KungFood.Integration.Tests/Households.
/// </summary>
public class HouseholdOwnersOverTheApi
{
    private static readonly Guid HouseholdId = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private static readonly string Owners = $"/api/households/{HouseholdId}/owners";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Ana, HouseholdId);
        return site;
    }

    private static Household CreateHousehold(HouseholdRole anaRole) =>
        new(
            HouseholdId,
            "Home",
            [new Member(Ana, "Ana", anaRole), new Member(Ben, "Ben", HouseholdRole.Owner)]
        );

    private static Result<Household> CreateRefusal(string refusal) =>
        Result.Fail<Household>(
            refusal switch
            {
                "not-an-owner" => new NotAnOwner(),
                "last-owner" => new LastOwner(),
                "no-such-member" => new NoSuchMember(),
                _ => new NoSuchHousehold(),
            }
        );

    [Test]
    public async Task Making_an_owner_sends_the_command_and_answers_the_household()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<MakeOwner>(c =>
                c.Caller.AccountId == Ana
                && c.Caller.HouseholdId == HouseholdId
                && c.AccountId == Ben
            )
            .RespondWith(Result.Ok(CreateHousehold(HouseholdRole.Owner)));

        var response = await site.CreateClient(Ana).PutAsync($"{Owners}/{Ben}", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("role").GetString()).IsEqualTo("Owner");
        var owners = body.GetProperty("members")
            .EnumerateArray()
            .Count(m => m.GetProperty("role").GetString() == "Owner");
        await Assert.That(owners).IsEqualTo(2);
    }

    [Test]
    public async Task Stepping_down_sends_the_command_and_answers_the_household()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<StepDownAsOwner>(c =>
                c.Caller.AccountId == Ana && c.Caller.HouseholdId == HouseholdId
            )
            .RespondWith(Result.Ok(CreateHousehold(HouseholdRole.Member)));

        var response = await site.CreateClient(Ana).DeleteAsync($"{Owners}/me");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("role").GetString()).IsEqualTo("Member");
    }

    [Test]
    [Arguments("PUT", "not-an-owner", 403, "owner-only")]
    [Arguments("PUT", "no-such-member", 404, "no-such-member")]
    [Arguments("PUT", "no-such-household", 404, "no-such-household")]
    [Arguments("DELETE", "not-an-owner", 403, "owner-only")]
    [Arguments("DELETE", "last-owner", 409, "last-owner")]
    [Arguments("DELETE", "no-such-household", 404, "no-such-household")]
    public async Task A_refusal_of_the_handler_is_its_problem(
        string method,
        string refusal,
        int status,
        string slug
    )
    {
        using var site = CreateSite();
        if (method == "PUT")
            site.Bus.WhenInvokedMessageOf<MakeOwner>(_ => true).RespondWith(CreateRefusal(refusal));
        else
            site.Bus.WhenInvokedMessageOf<StepDownAsOwner>(_ => true)
                .RespondWith(CreateRefusal(refusal));
        var client = site.CreateClient(Ana);

        var response =
            method == "PUT"
                ? await client.PutAsync($"{Owners}/{Ben}", null)
                : await client.DeleteAsync($"{Owners}/me");

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    [Test]
    public async Task A_signed_out_request_is_refused_before_the_bus()
    {
        using var site = CreateSite();

        var put = await site.CreateClient().PutAsync($"{Owners}/{Ben}", null);
        var delete = await site.CreateClient().DeleteAsync($"{Owners}/me");

        await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(delete.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task An_account_that_is_not_a_member_gets_a_404_before_the_bus()
    {
        using var site = CreateSite();
        var stranger = site.CreateClient(Guid.NewGuid());

        var put = await stranger.PutAsync($"{Owners}/{Ben}", null);
        var delete = await stranger.DeleteAsync($"{Owners}/me");

        await Assert.That(put.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(delete.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.Bus.Invoked.OfType<MakeOwner>()).IsEmpty();
        await Assert.That(site.Bus.Invoked.OfType<StepDownAsOwner>()).IsEmpty();
    }
}
