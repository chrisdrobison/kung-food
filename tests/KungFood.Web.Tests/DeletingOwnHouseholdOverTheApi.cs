using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>The endpoints an owner deletes their household with, and the notices others read; the rules are tested on Postgres.</summary>
public class DeletingOwnHouseholdOverTheApi
{
    private static readonly Guid HouseholdId = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Cy = Guid.NewGuid();
    private static readonly DateTimeOffset SignedIn = new(2026, 12, 20, 11, 58, 0, TimeSpan.Zero);
    private static readonly string Deletion = $"/api/households/{HouseholdId}/deletion";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Ana, HouseholdId);
        return site;
    }

    [Test]
    public async Task The_preview_asks_for_the_caller_s_household_and_answers_what_it_holds()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetHouseholdDeletionPreview>(q =>
                q.Caller.AccountId == Ana && q.Caller.HouseholdId == HouseholdId
            )
            .RespondWith(
                Result.Ok(new HouseholdDeletionPreview("Rivera Kitchen", 3, 12, 40, 2048))
            );

        var response = await site.CreateClient(Ana).GetAsync(Deletion);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["name", "members", "recipes", "photos", "bytes"]);
        await Assert.That(body.GetProperty("name").GetString()).IsEqualTo("Rivera Kitchen");
        await Assert.That(body.GetProperty("members").GetInt32()).IsEqualTo(3);
        await Assert.That(body.GetProperty("recipes").GetInt32()).IsEqualTo(12);
        await Assert.That(body.GetProperty("photos").GetInt32()).IsEqualTo(40);
        await Assert.That(body.GetProperty("bytes").GetInt64()).IsEqualTo(2048);
    }

    [Test]
    public async Task A_member_who_is_not_an_owner_is_refused_the_preview_as_owner_only()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<GetHouseholdDeletionPreview>()
            .RespondWith(Result.Fail<HouseholdDeletionPreview>(new NotAnOwner()));

        var response = await site.CreateClient(Ana).GetAsync(Deletion);

        await AssertProblem(response, 403, "owner-only");
    }

    [Test]
    public async Task Deleting_sends_the_caller_the_name_and_the_sign_in_time_and_answers_202()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<DeleteOwnHousehold>(c =>
                c.Caller.AccountId == Ana
                && c.Caller.HouseholdId == HouseholdId
                && c.Name == "Rivera Kitchen"
                && c.SignedInAt == SignedIn
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync(Deletion, new { name = "Rivera Kitchen" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
    }

    [Test]
    [Arguments(typeof(RecentSignInRequired), 403, "sign-in-again")]
    [Arguments(typeof(NotAnOwner), 403, "owner-only")]
    [Arguments(typeof(HouseholdNameMismatch), 400, "household-name-mismatch")]
    [Arguments(typeof(NoSuchHousehold), 404, "no-such-household")]
    public async Task A_refusal_of_the_deletion_is_answered_with_its_problem(
        Type error,
        int status,
        string slug
    )
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<DeleteOwnHousehold>()
            .RespondWith(Result.Fail((IError)Activator.CreateInstance(error)!));

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync(Deletion, new { name = "Rivera Kitchen" });

        await AssertProblem(response, status, slug);
    }

    [Test]
    public async Task Nobody_signed_in_gets_401_and_an_account_that_is_not_a_member_gets_404_and_nothing_is_asked()
    {
        using var site = CreateSite();

        var anonymous = await site.CreateClient().GetAsync(Deletion);
        var stranger = await site.CreateClient(Cy, SignedIn)
            .PostAsJsonAsync(Deletion, new { name = "Rivera Kitchen" });

        await Assert.That(anonymous.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await AssertProblem(stranger, 404, "no-such-household");
        await Assert.That(FindSent<GetHouseholdDeletionPreview>(site)).IsEmpty();
        await Assert.That(FindSent<DeleteOwnHousehold>(site)).IsEmpty();
    }

    [Test]
    public async Task The_notices_are_those_of_the_signed_in_account_newest_first()
    {
        using var site = new EdgeOnlySite();
        var id = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        site.Bus.WhenInvokedMessageOf<ListHouseholdDeletionNotices>(q => q.AccountId == Cy)
            .RespondWith(
                Result.Ok<IReadOnlyList<HouseholdDeletionNotice>>([
                    new HouseholdDeletionNotice(id, "Rivera Kitchen", "Ana", at),
                ])
            );

        var response = await site.CreateClient(Cy).GetAsync("/api/households/deletion-notices");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var notice = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .Single();
        await Assert
            .That(notice.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "householdName", "deletedBy", "deletedAt"]);
        await Assert.That(notice.GetProperty("id").GetGuid()).IsEqualTo(id);
        await Assert
            .That(notice.GetProperty("householdName").GetString())
            .IsEqualTo("Rivera Kitchen");
        await Assert.That(notice.GetProperty("deletedBy").GetString()).IsEqualTo("Ana");
    }

    [Test]
    public async Task Dismissing_sends_the_account_and_the_notice_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        var id = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<DismissHouseholdDeletionNotice>(c =>
                c.AccountId == Cy && c.NoticeId == id
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Cy)
            .DeleteAsync($"/api/households/deletion-notices/{id}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Nobody_signed_in_gets_401_from_both_notice_endpoints_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();

        var list = await site.CreateClient().GetAsync("/api/households/deletion-notices");
        var dismiss = await site.CreateClient()
            .DeleteAsync($"/api/households/deletion-notices/{Guid.NewGuid()}");

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(dismiss.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(FindSent<ListHouseholdDeletionNotices>(site)).IsEmpty();
        await Assert.That(FindSent<DismissHouseholdDeletionNotice>(site)).IsEmpty();
    }

    private static async Task AssertProblem(HttpResponseMessage response, int status, string slug)
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    private static List<T> FindSent<T>(EdgeOnlySite site) =>
        [.. site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];
}
