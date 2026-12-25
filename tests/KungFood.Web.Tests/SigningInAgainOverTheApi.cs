using System.Net;
using System.Net.Http.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.StandIns;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>The time of the sign-in that made a session, kept in its cookie, and Google's account chooser when signing in again.</summary>
public class SigningInAgainOverTheApi
{
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task A_sign_in_makes_a_cookie_that_carries_the_time_it_happened()
    {
        var clock = new SteppedClock(Start);
        using var site = new EdgeOnlySite(cookieSessions: true, clock: clock);

        var cookie = await RegisterAsync(site);

        await Assert.That(ReadSignInTime(site, cookie)).IsEqualTo(Start.ToString("O"));
    }

    [Test]
    public async Task Sliding_renewal_gives_a_new_cookie_that_still_carries_the_first_sign_in_time()
    {
        var clock = new SteppedClock(Start);
        using var site = new EdgeOnlySite(cookieSessions: true, clock: clock);
        site.MakeInstanceAdmin(Sam);
        site.Bus.WhenInvokedMessageOf<GetAdminOverview>()
            .RespondWith(
                Result.Ok(
                    new AdminOverviewSummary(
                        1,
                        0,
                        1,
                        1,
                        0,
                        KungFood.Domain.Admin.SignUpMode.Open,
                        0,
                        0,
                        0m,
                        Start,
                        null,
                        null,
                        new KungFood.Domain.Admin.HouseholdsToCheck([], 0)
                    )
                )
            );
        site.Bus.WhenInvokedMessageOf<GetAccount>()
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));
        var first = await RegisterAsync(site);
        clock.Advance(TimeSpan.FromDays(8));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/overview");
        request.Headers.Add("Cookie", $"kf.session={first}");
        var response = await site.CreateClient().SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var renewed = ReadSessionCookie(response);
        await Assert.That(renewed).IsNotEqualTo(first);
        await Assert.That(ReadSignInTime(site, renewed)).IsEqualTo(Start.ToString("O"));
    }

    [Test]
    public async Task Signing_in_again_with_google_asks_for_the_account_chooser_with_the_accounts_email_as_the_hint()
    {
        await using var google = await StandInGoogle.StartAsync();
        using var site = new EdgeOnlySite(googleAuthority: google.Authority);
        site.Bus.WhenInvokedMessageOf<GetAccount>()
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));

        var response = await site.CreateClient(Sam, followRedirects: false)
            .GetAsync("/api/auth/google/sign-in?reauthenticate=true&returnUrl=/admin/accounts");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var query = System.Web.HttpUtility.ParseQueryString(response.Headers.Location!.Query);
        await Assert.That(query["prompt"]).IsEqualTo("select_account");
        await Assert.That(query["login_hint"]).IsEqualTo("sam@example.com");
    }

    [Test]
    public async Task An_ordinary_google_sign_in_gives_no_hint()
    {
        await using var google = await StandInGoogle.StartAsync();
        using var site = new EdgeOnlySite(googleAuthority: google.Authority);

        var response = await site.CreateClient(followRedirects: false)
            .GetAsync("/api/auth/google/sign-in");

        var query = System.Web.HttpUtility.ParseQueryString(response.Headers.Location!.Query);
        await Assert.That(query["login_hint"]).IsNull();
    }

    private static async Task<string> RegisterAsync(EdgeOnlySite site)
    {
        site.Bus.WhenInvokedMessageOf<StartRegistration>(_ => true)
            .RespondWith(Result.Ok(new Account(Sam, "sam@example.com", "Sam")));
        site.Bus.WhenInvokedMessageOf<RegisterAccountWithPassword>(_ => true)
            .RespondWith(Result.Ok());
        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", "correct horse battery")
            );
        return ReadSessionCookie(response);
    }

    private static string ReadSessionCookie(HttpResponseMessage response) =>
        response
            .Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("kf.session="))
            .Split(';')[0]["kf.session=".Length..];

    private static string? ReadSignInTime(EdgeOnlySite site, string cookie) =>
        site
            .Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(EdgeOnlySite.ApplicationCookieScheme)
            .TicketDataFormat.Unprotect(cookie)
            ?.Properties.GetString(SessionSignInTime.Key);

    private sealed class SteppedClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
