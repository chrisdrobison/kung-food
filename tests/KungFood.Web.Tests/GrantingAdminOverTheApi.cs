using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Domain.Admin;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The endpoints that grant and revoke admin and read the activity log, and what each refusal answers; the rules are tested on Postgres.
/// </summary>
public class GrantingAdminOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private static readonly DateTimeOffset SignedIn = new(2026, 12, 19, 11, 58, 0, TimeSpan.Zero);

    [Test]
    public async Task Granting_admin_sends_who_asked_who_it_is_for_and_when_the_session_signed_in_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GrantAdmin>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsync($"/api/admin/accounts/{Ben}/admin", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(site.FindSent<GrantAdmin>())
            .IsEquivalentTo([new GrantAdmin(Ana, Ben, SignedIn)]);
    }

    [Test]
    public async Task Revoking_admin_sends_who_asked_who_it_is_for_and_when_the_session_signed_in_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<RevokeAdmin>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana, SignedIn)
            .DeleteAsync($"/api/admin/accounts/{Ben}/admin");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(site.FindSent<RevokeAdmin>())
            .IsEquivalentTo([new RevokeAdmin(Ana, Ben, SignedIn)]);
    }

    [Test]
    public async Task A_session_that_carries_no_sign_in_time_sends_none()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GrantAdmin>().RespondWith(Result.Ok());

        await site.CreateClient(Ana).PostAsync($"/api/admin/accounts/{Ben}/admin", null);

        await Assert
            .That(site.FindSent<GrantAdmin>())
            .IsEquivalentTo([new GrantAdmin(Ana, Ben, null)]);
    }

    [Test]
    [Arguments(
        "grant",
        typeof(RecentSignInRequired),
        403,
        "sign-in-again",
        "Sign in again to continue."
    )]
    [Arguments(
        "grant",
        typeof(NoSuchAccount),
        404,
        "no-such-account",
        "There is no account with that id."
    )]
    [Arguments(
        "revoke",
        typeof(RecentSignInRequired),
        403,
        "sign-in-again",
        "Sign in again to continue."
    )]
    [Arguments(
        "revoke",
        typeof(LastAdmin),
        409,
        "last-admin",
        "The server needs at least one admin."
    )]
    [Arguments(
        "revoke",
        typeof(NoSuchAccount),
        404,
        "no-such-account",
        "There is no account with that id."
    )]
    public async Task A_refusal_is_answered_with_its_status_and_problem(
        string verb,
        Type error,
        int status,
        string slug,
        string detail
    )
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var failed = Result.Fail((IError)Activator.CreateInstance(error)!);
        site.Bus.WhenInvokedMessageOf<GrantAdmin>().RespondWith(failed);
        site.Bus.WhenInvokedMessageOf<RevokeAdmin>().RespondWith(failed);
        var client = site.CreateClient(Ana, SignedIn);

        var response =
            verb == "grant"
                ? await client.PostAsync($"/api/admin/accounts/{Ben}/admin", null)
                : await client.DeleteAsync($"/api/admin/accounts/{Ben}/admin");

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

    [Test]
    public async Task An_account_that_is_not_an_admin_gets_404_from_both_and_from_the_activity_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        var client = site.CreateClient(Ben, SignedIn);

        var grant = await client.PostAsync($"/api/admin/accounts/{Ben}/admin", null);
        var revoke = await client.DeleteAsync($"/api/admin/accounts/{Ana}/admin");
        var activity = await client.GetAsync("/api/admin/activity");

        await Assert.That(grant.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(revoke.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(activity.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(site.FindSent<GrantAdmin>()).IsEmpty();
        await Assert.That(site.FindSent<RevokeAdmin>()).IsEmpty();
        await Assert.That(site.FindSent<ListAdminActions>()).IsEmpty();
    }

    [Test]
    public async Task The_activity_is_asked_for_by_admin_target_and_page_and_answered_in_the_wire_shape()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        var at = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
        var entryId = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListAdminActions>()
            .RespondWith(
                Result.Ok(
                    new AdminActionPage(
                        [
                            new AdminActionEntry(
                                entryId,
                                Ana,
                                "ana@example.com",
                                "Ana",
                                AdminActionKind.AdminRevoked,
                                AdminTargetKind.Account,
                                Ben,
                                "ben@example.com",
                                null,
                                at
                            ),
                        ],
                        51,
                        2,
                        50
                    )
                )
            );

        var response = await site.CreateClient(Ana)
            .GetAsync($"/api/admin/activity?admin={Ana}&target={Ben}&page=2");
        await site.CreateClient(Ana).GetAsync("/api/admin/activity");

        await Assert
            .That(site.FindSent<ListAdminActions>())
            .IsEquivalentTo([
                new ListAdminActions(Ana, Ben, 2),
                new ListAdminActions(null, null, 1),
            ]);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["entries", "total", "page", "pageSize"]);
        await Assert.That(body.GetProperty("total").GetInt32()).IsEqualTo(51);
        var entry = body.GetProperty("entries").EnumerateArray().Single();
        await Assert
            .That(entry.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "id",
                "adminAccountId",
                "adminEmail",
                "adminName",
                "action",
                "targetKind",
                "targetId",
                "targetName",
                "details",
                "at",
            ]);
        await Assert.That(entry.GetProperty("adminName").GetString()).IsEqualTo("Ana");
        await Assert.That(entry.GetProperty("action").GetString()).IsEqualTo("admin-revoked");
        await Assert.That(entry.GetProperty("targetKind").GetString()).IsEqualTo("account");
        await Assert.That(entry.GetProperty("targetName").GetString()).IsEqualTo("ben@example.com");
        await Assert.That(entry.GetProperty("details").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(entry.GetProperty("at").GetDateTimeOffset()).IsEqualTo(at);
    }
}
