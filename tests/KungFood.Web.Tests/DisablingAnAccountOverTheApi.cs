using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.Web.Auth;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// The endpoints that disable and enable an account, what each refusal answers, and how a disabled account's sign-in and open session are
/// answered; the rules are tested on Postgres, and passkey and Google sign-in end to end in KungFood.Integration.Tests.
/// </summary>
public class DisablingAnAccountOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private const string Password = "correct horse battery";

    [Test]
    public async Task Disabling_sends_who_asked_and_who_it_is_for_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<DisableAccount>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana)
            .PostAsync($"/api/admin/accounts/{Ben}/disabled", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(FindSent<DisableAccount>(site))
            .IsEquivalentTo([new DisableAccount(Ana, Ben)]);
    }

    [Test]
    public async Task Enabling_sends_who_asked_and_who_it_is_for_and_answers_204()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<EnableAccount>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana)
            .DeleteAsync($"/api/admin/accounts/{Ben}/disabled");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(FindSent<EnableAccount>(site))
            .IsEquivalentTo([new EnableAccount(Ana, Ben)]);
    }

    [Test]
    [Arguments(
        "disable",
        typeof(NoSuchAccount),
        404,
        "no-such-account",
        "There is no account with that id."
    )]
    [Arguments(
        "disable",
        typeof(CannotDisableOwnAccount),
        409,
        "disable-own-account",
        "You can't disable your own account."
    )]
    [Arguments(
        "disable",
        typeof(LastAdmin),
        409,
        "last-admin",
        "The server needs at least one admin."
    )]
    [Arguments(
        "enable",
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
        site.Bus.WhenInvokedMessageOf<DisableAccount>().RespondWith(failed);
        site.Bus.WhenInvokedMessageOf<EnableAccount>().RespondWith(failed);
        var client = site.CreateClient(Ana);

        var response =
            verb == "disable"
                ? await client.PostAsync($"/api/admin/accounts/{Ben}/disabled", null)
                : await client.DeleteAsync($"/api/admin/accounts/{Ben}/disabled");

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
    public async Task An_account_that_is_not_an_admin_gets_404_from_both_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        var client = site.CreateClient(Ben);

        var disable = await client.PostAsync($"/api/admin/accounts/{Ana}/disabled", null);
        var enable = await client.DeleteAsync($"/api/admin/accounts/{Ana}/disabled");

        await Assert.That(disable.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(enable.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(FindSent<DisableAccount>(site)).IsEmpty();
        await Assert.That(FindSent<EnableAccount>(site)).IsEmpty();
    }

    [Test]
    public async Task Signing_in_with_the_right_password_to_a_disabled_account_is_a_403_with_its_problem_and_no_session()
    {
        using var site = new EdgeOnlySite();
        site.DisableAccount(Ben);
        StubStoredPassword(site);

        var response = await SignInAsync(site, Password);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:account-disabled");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo("This account is disabled by the server's admin.");
        await Assert
            .That(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any())
            .IsFalse();
    }

    [Test]
    public async Task A_wrong_password_for_a_disabled_account_is_the_ordinary_refusal_and_is_counted()
    {
        using var site = new EdgeOnlySite();
        site.DisableAccount(Ben);
        StubStoredPassword(site);

        var response = await SignInAsync(site, "not the password");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(FindSent<RecordPasswordAttempt>(site))
            .IsEquivalentTo([new RecordPasswordAttempt(Ben, false)]);
        await Assert.That(FindSent<CheckSignIn>(site)).IsEmpty();
    }

    [Test]
    public async Task An_open_session_is_answered_401_on_its_next_request_once_its_account_is_disabled()
    {
        using var site = new EdgeOnlySite(cookieSessions: true);
        site.Bus.WhenInvokedMessageOf<GetAccount>()
            .RespondWith(Result.Ok(new Account(Ben, "ben@example.com", "Ben")));
        var cookie = await RegisterAsync(site);
        var before = await GetMeAsync(site, cookie);

        site.DisableAccount(Ben);
        var after = await GetMeAsync(site, cookie);

        await Assert.That(before.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(after.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith("kf.session=;")))
            .IsTrue();
    }

    private static async Task<string> RegisterAsync(EdgeOnlySite site)
    {
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true)
            .RespondWith(Result.Ok(new Account(Ben, "ben@example.com", "Ben")));
        site.Bus.WhenInvokedMessageOf<RegisterAccountWithPassword>(_ => true)
            .RespondWith(Result.Ok());
        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("ben@example.com", "Ben", Password)
            );
        return response
            .Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("kf.session="))
            .Split(';')[0]["kf.session=".Length..];
    }

    private static Task<HttpResponseMessage> GetMeAsync(EdgeOnlySite site, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", $"kf.session={cookie}");
        return site.CreateClient().SendAsync(request);
    }

    private static void StubStoredPassword(EdgeOnlySite site)
    {
        site.Bus.WhenInvokedMessageOf<FindPasswordHashByEmail>(_ => true)
            .RespondWith(
                Result.Ok(
                    new PasswordToCheck(
                        Ben,
                        site.Services.GetRequiredService<PasswordHashing>().Hash(Password)
                    )
                )
            );
        site.Bus.WhenInvokedMessageOf<RecordPasswordAttempt>(_ => true).RespondWith(Result.Ok());
        site.Bus.WhenInvokedMessageOf<GetAccount>()
            .RespondWith(Result.Ok(new Account(Ben, "ben@example.com", "Ben")));
    }

    private static Task<HttpResponseMessage> SignInAsync(EdgeOnlySite site, string password) =>
        site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/sign-in/password",
                new PasswordCredentials("ben@example.com", password)
            );

    private static List<T> FindSent<T>(EdgeOnlySite site) =>
        [.. site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];
}
