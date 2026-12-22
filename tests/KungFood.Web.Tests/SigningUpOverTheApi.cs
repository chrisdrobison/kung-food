using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Accounts;
using KungFood.StandIns;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>
/// What the edge sends and answers for the sign-up mode and for an invitation's token: the endpoints, the problems and the Google form. The
/// rules are tested on Postgres in KungFood.Integration.Tests; the passkey's finish step needs an attestation this host cannot make.
/// </summary>
public class SigningUpOverTheApi
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private const string Token = "token-the-owner-shared-token-the-owner-shared";

    [Test]
    [Arguments(Domain.Admin.SignUpMode.InviteOnly, true)]
    [Arguments(Domain.Admin.SignUpMode.Open, false)]
    public async Task Anyone_can_ask_whether_the_server_is_invite_only(
        Domain.Admin.SignUpMode mode,
        bool inviteOnly
    )
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<GetSignUpMode>().RespondWith(Result.Ok(mode));

        var response = await site.CreateClient().GetAsync("/api/auth/sign-ups");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("inviteOnly").GetBoolean()).IsEqualTo(inviteOnly);
    }

    [Test]
    public async Task An_admin_reads_the_mode_by_name()
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<GetSignUpMode>()
            .RespondWith(Result.Ok(Domain.Admin.SignUpMode.InviteOnly));

        var response = await site.CreateClient(Ana).GetAsync("/api/admin/sign-ups");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("mode").GetString()).IsEqualTo("inviteOnly");
    }

    [Test]
    [Arguments("inviteOnly", Domain.Admin.SignUpMode.InviteOnly)]
    [Arguments("open", Domain.Admin.SignUpMode.Open)]
    public async Task An_admin_sets_the_mode_and_the_message_names_who_and_which(
        string mode,
        Domain.Admin.SignUpMode expected
    )
    {
        using var site = new EdgeOnlySite();
        site.MakeInstanceAdmin(Ana);
        site.Bus.WhenInvokedMessageOf<SetSignUpMode>().RespondWith(Result.Ok());

        var response = await site.CreateClient(Ana)
            .PutAsJsonAsync("/api/admin/sign-ups", new { mode });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(FindSent<SetSignUpMode>(site))
            .IsEquivalentTo([new SetSignUpMode(Ana, expected)]);
    }

    [Test]
    public async Task An_account_that_is_not_an_admin_gets_404_from_both_and_nothing_is_asked()
    {
        using var site = new EdgeOnlySite();
        var client = site.CreateClient(Ben);

        var read = await client.GetAsync("/api/admin/sign-ups");
        var write = await client.PutAsJsonAsync("/api/admin/sign-ups", new { mode = "open" });

        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(write.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(FindSent<GetSignUpMode>(site)).IsEmpty();
        await Assert.That(FindSent<SetSignUpMode>(site)).IsEmpty();
    }

    [Test]
    [Arguments(
        "/api/auth/register/begin",
        typeof(SignUpsClosed),
        403,
        "sign-ups-closed",
        "Ask someone on this server for an invitation."
    )]
    [Arguments(
        "/api/auth/register/begin",
        typeof(InvitationNotUsable),
        404,
        "invitation-not-usable",
        "That invitation cannot be used. It may have expired, been used or been withdrawn."
    )]
    [Arguments(
        "/api/auth/register/begin",
        typeof(InvitationForAnotherEmail),
        403,
        "invitation-for-another-email",
        "This invitation is for another email address."
    )]
    [Arguments(
        "/api/auth/register/password",
        typeof(InvitationForAnotherEmail),
        403,
        "invitation-for-another-email",
        "This invitation is for another email address."
    )]
    [Arguments(
        "/api/auth/register/password",
        typeof(SignUpsClosed),
        403,
        "sign-ups-closed",
        "Ask someone on this server for an invitation."
    )]
    [Arguments(
        "/api/auth/register/password",
        typeof(InvitationNotUsable),
        404,
        "invitation-not-usable",
        "That invitation cannot be used. It may have expired, been used or been withdrawn."
    )]
    public async Task A_refused_registration_is_answered_with_its_status_and_problem(
        string path,
        Type error,
        int status,
        string slug,
        string detail
    )
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>()
            .RespondWith(Result.Fail<Account>((IError)Activator.CreateInstance(error)!));

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                path,
                new PasswordRegistration("sam@example.com", "Sam", "correct horse battery")
            );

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
    public async Task A_password_registration_sends_its_invitation_to_both_steps()
    {
        using var site = new EdgeOnlySite(cookieSessions: true);
        var sam = new Account(Guid.NewGuid(), "sam@example.com", "Sam");
        site.Bus.WhenInvokedMessageOf<StartRegistration>().RespondWith(Result.Ok(sam));
        site.Bus.WhenInvokedMessageOf<RegisterAccountWithPassword>().RespondWith(Result.Ok());

        var response = await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/password",
                new PasswordRegistration("sam@example.com", "Sam", "correct horse battery", Token)
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var sent = FindSent<object>(site);
        await Assert
            .That(sent.OfType<StartRegistration>().Single().InvitationToken)
            .IsEqualTo(Token);
        await Assert
            .That(sent.OfType<RegisterAccountWithPassword>().Single().InvitationToken)
            .IsEqualTo(Token);
    }

    [Test]
    public async Task A_passkey_registration_begins_with_its_invitation()
    {
        using var site = new EdgeOnlySite();
        site.Bus.WhenInvokedMessageOf<StartRegistration>()
            .RespondWith(Result.Ok(new Account(Guid.NewGuid(), "sam@example.com", "Sam")));

        await site.CreateClient()
            .PostAsJsonAsync(
                "/api/auth/register/begin",
                new PasskeyRegistration("sam@example.com", "Sam", Token)
            );

        await Assert
            .That(FindSent<StartRegistration>(site).Single().InvitationToken)
            .IsEqualTo(Token);
    }

    [Test]
    public async Task The_google_form_carries_the_token_to_the_callback_and_never_in_an_address()
    {
        await using var google = await StandInGoogle.StartAsync();
        using var site = new EdgeOnlySite(googleAuthority: google.Authority);
        var alex = google.CreatePerson();
        site.Bus.WhenInvokedMessageOf<SignInWithExternalLogin>()
            .RespondWith(Result.Ok(new Account(Guid.NewGuid(), alex.Email, "Alex")));

        var finished = await SignUpWithGoogleAsync(site, google, alex, Token);

        await Assert.That(finished.Begin.Contains(Token)).IsFalse();
        await Assert.That(finished.Finish.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(finished.Finish.Headers.Location!.OriginalString).IsEqualTo("/recipes");
        await Assert
            .That(FindSent<SignInWithExternalLogin>(site).Single().InvitationToken)
            .IsEqualTo(Token);
    }

    [Test]
    public async Task A_google_form_with_no_token_sends_none()
    {
        await using var google = await StandInGoogle.StartAsync();
        using var site = new EdgeOnlySite(googleAuthority: google.Authority);
        var alex = google.CreatePerson();
        site.Bus.WhenInvokedMessageOf<SignInWithExternalLogin>()
            .RespondWith(Result.Ok(new Account(Guid.NewGuid(), alex.Email, "Alex")));

        await SignUpWithGoogleAsync(site, google, alex, null);

        await Assert
            .That(FindSent<SignInWithExternalLogin>(site).Single().InvitationToken)
            .IsNull();
    }

    [Test]
    [Arguments(typeof(SignUpsClosed), "/sign-in?problem=sign-ups-closed")]
    [Arguments(typeof(InvitationNotUsable), "/sign-in?problem=invitation-not-usable")]
    [Arguments(typeof(InvitationForAnotherEmail), "/sign-in?problem=invitation-for-another-email")]
    public async Task A_google_refusal_sends_the_browser_back_to_the_sign_in_page_with_its_name(
        Type error,
        string expected
    )
    {
        await using var google = await StandInGoogle.StartAsync();
        using var site = new EdgeOnlySite(googleAuthority: google.Authority);
        var alex = google.CreatePerson();
        site.Bus.WhenInvokedMessageOf<SignInWithExternalLogin>()
            .RespondWith(Result.Fail<Account>((IError)Activator.CreateInstance(error)!));

        var finished = await SignUpWithGoogleAsync(site, google, alex, null);

        await Assert.That(finished.Finish.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(finished.Finish.Headers.Location!.OriginalString).IsEqualTo(expected);
    }

    /// <summary>Plays the browser: posts the form, approves at the stand-in provider, returns to the callback and finishes.</summary>
    private static async Task<(string Begin, HttpResponseMessage Finish)> SignUpWithGoogleAsync(
        EdgeOnlySite site,
        StandInGoogle google,
        StandInGoogleAccount person,
        string? invitation
    )
    {
        using var browser = site.Server.CreateClient();
        var fields = new Dictionary<string, string> { ["returnUrl"] = "/recipes" };
        if (invitation is not null)
            fields["invitation"] = invitation;
        var begun = await browser.PostAsync(
            "/api/auth/google/sign-in",
            new FormUrlEncodedContent(fields)
        );
        await Assert.That(begun.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var authorize = begun.Headers.Location!;

        using var provider = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        var approved = await provider.GetAsync(StandInGoogle.BuildSignedInUrl(authorize, person));
        await Assert.That(approved.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var callback = approved.Headers.Location!;

        var returned = await Send(browser, begun, callback.PathAndQuery);
        await Assert.That(returned.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var finish = returned.Headers.Location!;
        var finished = await Send(browser, returned, finish.OriginalString);
        return (authorize.OriginalString, finished);
    }

    /// <summary>Sends a request with the cookies the last response set.</summary>
    private static async Task<HttpResponseMessage> Send(
        HttpClient browser,
        HttpResponseMessage previous,
        string path
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Accept.ParseAdd("text/html");
        var cookies = previous.Headers.TryGetValues("Set-Cookie", out var set)
            ? set.Select(c => c.Split(';')[0])
            : [];
        if (cookies.Any())
            request.Headers.Add("Cookie", string.Join("; ", cookies));
        return await browser.SendAsync(request);
    }

    private static List<T> FindSent<T>(EdgeOnlySite site) =>
        [.. site.Bus.Invoked.OfType<Envelope>().Select(e => e.Message).OfType<T>()];
}
