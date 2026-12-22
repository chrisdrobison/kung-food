using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>The endpoint that deletes a household and what each refusal answers; the rules are tested on Postgres.</summary>
public class DeletingAHouseholdOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly DateTimeOffset SignedIn = new(2026, 12, 19, 11, 58, 0, TimeSpan.Zero);

    [Test]
    public async Task Asking_sends_who_asked_the_household_the_name_and_when_the_session_signed_in_and_answers_202()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<DeleteSuspendedHousehold>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync($"/api/admin/households/{Household}/deletion", new { name = "Alder" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert
            .That(FindSent<DeleteSuspendedHousehold>(site))
            .IsEquivalentTo([new DeleteSuspendedHousehold(Ana, Household, "Alder", SignedIn)]);
    }

    [Test]
    [Arguments(typeof(RecentSignInRequired), 403, "sign-in-again", "Sign in again to continue.")]
    [Arguments(
        typeof(HouseholdNotSuspended),
        409,
        "household-not-suspended",
        "Suspend the household first."
    )]
    [Arguments(
        typeof(HouseholdNameMismatch),
        400,
        "household-name-mismatch",
        "That is not the household's name."
    )]
    [Arguments(
        typeof(NoSuchHousehold),
        404,
        "no-such-household",
        "There is no household with that id."
    )]
    public async Task A_refusal_is_answered_with_its_status_and_problem(
        Type error,
        int status,
        string slug,
        string detail
    )
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<DeleteSuspendedHousehold>()
            .RespondWith(Result.Fail((IError)Activator.CreateInstance(error)!));

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync($"/api/admin/households/{Household}/deletion", new { name = "Alder" });

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }

    private static List<T> FindSent<T>(EdgeOnlySite site) =>
        [.. site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];
}
