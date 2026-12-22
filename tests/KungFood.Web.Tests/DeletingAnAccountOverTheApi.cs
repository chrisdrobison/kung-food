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
/// The endpoints that preview and delete an account, the person's own and an admin's, and what each refusal answers; the rules are tested
/// on Postgres.
/// </summary>
public class DeletingAnAccountOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private static readonly DateTimeOffset SignedIn = new(2026, 12, 20, 11, 58, 0, TimeSpan.Zero);

    [Test]
    public async Task The_own_preview_asks_for_the_signed_in_account_and_answers_the_household_names()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<GetAccountDeletionPreview>()
            .RespondWith(Result.Ok(new AccountDeletionPreview(["The Smiths", "Weekend cabin"])));

        var response = await site.CreateClient(Ben).GetAsync("/api/auth/account/deletion");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(FindSent<GetAccountDeletionPreview>(site))
            .IsEquivalentTo([new GetAccountDeletionPreview(Ben)]);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["households"]);
        await Assert
            .That(body.GetProperty("households").EnumerateArray().Select(h => h.GetString()!))
            .IsEquivalentTo(["The Smiths", "Weekend cabin"]);
    }

    [Test]
    public async Task The_own_deletion_sends_the_account_the_email_and_the_sign_in_time_answers_204_and_signs_the_session_out()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<DeleteAccount>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ben, SignedIn)
            .PostAsJsonAsync("/api/auth/account/deletion", new { email = "ben@example.com" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(FindSent<DeleteAccount>(site))
            .IsEquivalentTo([new DeleteAccount(Ben, Ben, "ben@example.com", SignedIn)]);
        await Assert.That(HasClearedSession(response)).IsTrue();
    }

    [Test]
    [Arguments(typeof(RecentSignInRequired), 403, "sign-in-again", "Sign in again to continue.")]
    [Arguments(
        typeof(AccountEmailMismatch),
        400,
        "account-email-mismatch",
        "That is not the account's email."
    )]
    [Arguments(typeof(LastAdmin), 409, "last-admin", "The server needs at least one admin.")]
    public async Task A_refusal_of_the_own_deletion_is_answered_with_its_problem_and_keeps_the_session(
        Type error,
        int status,
        string slug,
        string detail
    )
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<DeleteAccount>()
            .RespondWith(Result.Fail((IError)Activator.CreateInstance(error)!));

        var response = await site.CreateClient(Ben, SignedIn)
            .PostAsJsonAsync("/api/auth/account/deletion", new { email = "ben@example.com" });

        await AssertProblem(response, status, slug, detail);
        await Assert.That(HasClearedSession(response)).IsFalse();
    }

    [Test]
    public async Task Nobody_signed_in_gets_401_from_both_own_endpoints_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();

        var preview = await site.CreateClient().GetAsync("/api/auth/account/deletion");
        var deletion = await site.CreateClient()
            .PostAsJsonAsync("/api/auth/account/deletion", new { email = "ben@example.com" });

        await Assert.That(preview.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(deletion.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(FindSent<GetAccountDeletionPreview>(site)).IsEmpty();
        await Assert.That(FindSent<DeleteAccount>(site)).IsEmpty();
    }

    [Test]
    public async Task The_admin_preview_asks_for_the_account_in_the_path_and_answers_the_household_names()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GetAccountDeletionPreview>()
            .RespondWith(Result.Ok(new AccountDeletionPreview(["The Smiths"])));

        var response = await site.CreateClient(Ana).GetAsync($"/api/admin/accounts/{Ben}/deletion");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(FindSent<GetAccountDeletionPreview>(site))
            .IsEquivalentTo([new GetAccountDeletionPreview(Ben)]);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.GetProperty("households").EnumerateArray().Select(h => h.GetString()!))
            .IsEquivalentTo(["The Smiths"]);
    }

    [Test]
    public async Task The_admin_deletion_sends_who_asked_the_account_the_email_and_the_sign_in_time_and_answers_204_without_signing_out()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<DeleteAccount>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync(
                $"/api/admin/accounts/{Ben}/deletion",
                new { email = "ben@example.com" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(FindSent<DeleteAccount>(site))
            .IsEquivalentTo([new DeleteAccount(Ana, Ben, "ben@example.com", SignedIn)]);
        await Assert.That(HasClearedSession(response)).IsFalse();
    }

    [Test]
    public async Task An_admin_deleting_their_own_account_from_the_admin_endpoint_is_signed_out()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<DeleteAccount>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync(
                $"/api/admin/accounts/{Ana}/deletion",
                new { email = "ana@example.com" }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(HasClearedSession(response)).IsTrue();
    }

    [Test]
    [Arguments(typeof(RecentSignInRequired), 403, "sign-in-again", "Sign in again to continue.")]
    [Arguments(
        typeof(AccountEmailMismatch),
        400,
        "account-email-mismatch",
        "That is not the account's email."
    )]
    [Arguments(typeof(LastAdmin), 409, "last-admin", "The server needs at least one admin.")]
    [Arguments(typeof(NoSuchAccount), 404, "no-such-account", "There is no account with that id.")]
    public async Task A_refusal_of_the_admin_deletion_is_answered_with_its_problem(
        Type error,
        int status,
        string slug,
        string detail
    )
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<DeleteAccount>()
            .RespondWith(Result.Fail((IError)Activator.CreateInstance(error)!));

        var response = await site.CreateClient(Ana, SignedIn)
            .PostAsJsonAsync(
                $"/api/admin/accounts/{Ana}/deletion",
                new { email = "ana@example.com" }
            );

        await AssertProblem(response, status, slug, detail);
        await Assert.That(HasClearedSession(response)).IsFalse();
    }

    [Test]
    public async Task An_unknown_account_has_no_preview()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GetAccountDeletionPreview>()
            .RespondWith(Result.Fail<AccountDeletionPreview>(new NoSuchAccount()));

        var response = await site.CreateClient(Ana).GetAsync($"/api/admin/accounts/{Ben}/deletion");

        await AssertProblem(response, 404, "no-such-account", "There is no account with that id.");
    }

    [Test]
    public async Task An_account_that_is_not_an_admin_gets_404_from_both_admin_endpoints_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        var client = site.CreateClient(Ben, SignedIn);

        var preview = await client.GetAsync($"/api/admin/accounts/{Ana}/deletion");
        var deletion = await client.PostAsJsonAsync(
            $"/api/admin/accounts/{Ana}/deletion",
            new { email = "ana@example.com" }
        );

        await Assert.That(preview.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(deletion.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(FindSent<GetAccountDeletionPreview>(site)).IsEmpty();
        await Assert.That(FindSent<DeleteAccount>(site)).IsEmpty();
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        int status,
        string slug,
        string detail
    )
    {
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

    private static bool HasClearedSession(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
        && cookies.Any(c => c.StartsWith("kf.session=;"));

    private static List<T> FindSent<T>(EdgeOnlySite site) =>
        [.. site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];
}
