using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Households;

namespace KungFood.Web.Tests;

/// <summary>
/// Renaming a household and nothing behind it (EdgeOnlySite). Who may rename, and the name's limits, are tested in
/// KungFood.Specs/Rules/Households and on Postgres in KungFood.Integration.Tests/Households.
/// </summary>
public class HouseholdNameOverTheApi
{
    private static readonly Guid HouseholdId = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly string Url = $"/api/households/{HouseholdId}";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, HouseholdId);
        return site;
    }

    [Test]
    public async Task Renaming_sends_the_command_and_answers_the_household_as_renamed()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<RenameHousehold>(c =>
                c.Caller.AccountId == Sam
                && c.Caller.HouseholdId == HouseholdId
                && c.Name == "The Coles"
            )
            .RespondWith(
                Result.Ok(
                    new Household(
                        HouseholdId,
                        "The Coles",
                        [new Member(Sam, "Sam", Domain.Households.HouseholdRole.Owner)]
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(Url, new HouseholdChanges("The Coles"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "name", "role", "members", "suspended"]);
        await Assert.That(body.GetProperty("name").GetString()).IsEqualTo("The Coles");
        await Assert.That(body.GetProperty("role").GetString()).IsEqualTo("Owner");
    }

    [Test]
    [Arguments("missing", 400, "household-name-missing")]
    [Arguments("too-long", 400, "household-name-too-long")]
    [Arguments("not-an-owner", 403, "owner-only")]
    public async Task A_refusal_of_the_handler_is_its_problem(
        string refusal,
        int status,
        string slug
    )
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<RenameHousehold>(_ => true)
            .RespondWith(
                Result.Fail<Household>(
                    refusal switch
                    {
                        "missing" => new HouseholdNameMissing(),
                        "too-long" => new HouseholdNameTooLong(100),
                        _ => new NotAnOwner(),
                    }
                )
            );

        var response = await site.CreateClient(Sam).PutAsJsonAsync(Url, new HouseholdChanges(" "));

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

        var response = await site.CreateClient()
            .PutAsJsonAsync(Url, new HouseholdChanges("The Coles"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    public async Task An_account_that_is_not_a_member_gets_a_404_before_the_bus_renames_anything()
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Guid.NewGuid())
            .PutAsJsonAsync(Url, new HouseholdChanges("The Coles"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.Bus.Invoked.OfType<RenameHousehold>()).IsEmpty();
    }
}
