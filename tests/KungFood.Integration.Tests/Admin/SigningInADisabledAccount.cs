using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Google;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Admin;

// The real API, session cookie and database. What each answer means is tested in KungFood.Web.Tests/DisablingAnAccountOverTheApi;
// here the disabled flag is set in the database and the real passkey, Google and cookie paths, which the edge cannot drive, read it.
public class SigningInADisabledAccount
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_passkey_is_refused_with_account_disabled_and_the_open_session_ends_and_enabling_restores_both_ways_in()
    {
        var passkey = new SoftwareAuthenticator();
        using var open = WebBrowser();
        var account = await RegisterWithPasskey(open, passkey);
        var before = await open.Get("/api/auth/me");

        await SetDisabledAsync(account.Id, true);
        var session = await open.Get("/api/auth/me");
        using var again = WebBrowser();
        var refused = await SignInWithPasskey(again, passkey);
        await SetDisabledAsync(account.Id, false);
        using var enabled = WebBrowser();
        var restored = await SignInWithPasskey(enabled, passkey);

        await Assert.That(before.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(session.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await AssertProblem(refused, "account-disabled");
        await Assert.That(again.Cookies.Keys).DoesNotContain("kf.session");
        await Assert.That(restored.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_google_sign_in_is_sent_back_to_the_sign_in_page_with_account_disabled_and_gets_no_session()
    {
        var alex = System.Google.NewPerson();
        using var first = ApiBrowser(navigating: false);
        await GoogleFlow.Run(first, System.Google, "/api/auth/google/sign-in", alex);
        var account = (
            await (await first.Get("/api/auth/me")).Content.ReadFromJsonAsync<AccountBody>()
        )!;
        await SetDisabledAsync(account.Id, true);
        using var browser = ApiBrowser(navigating: true);

        var back = await GoogleFlow.Run(browser, System.Google, "/api/auth/google/sign-in", alex);

        await Assert.That(back.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert
            .That(back.Headers.Location!.OriginalString)
            .IsEqualTo("/sign-in?problem=account-disabled");
        await Assert.That(browser.Cookies.Keys).DoesNotContain("kf.session");
    }

    private Browser WebBrowser() => new(System.App.GetEndpoint("web", "http"));

    private Browser ApiBrowser(bool navigating) =>
        new(System.App.GetEndpoint("api", "http"), followRedirects: false, navigating);

    private static string NewEmail() => $"sam.{Guid.NewGuid():N}@example.com";

    private static async Task<AccountBody> RegisterWithPasskey(
        Browser browser,
        SoftwareAuthenticator passkey
    )
    {
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new { email = NewEmail(), displayName = "Sam" }
        );
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }

    private static async Task<HttpResponseMessage> SignInWithPasskey(
        Browser browser,
        SoftwareAuthenticator passkey
    )
    {
        var begin = await browser.Post("/api/auth/sign-in/begin");
        return await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
    }

    private static async Task AssertProblem(HttpResponseMessage response, string slug)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    private async Task SetDisabledAsync(Guid accountId, bool disabled)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """UPDATE "Accounts" SET "DisabledAt" = CASE WHEN @disabled THEN now() END WHERE "Id" = @id""",
            connection
        );
        command.Parameters.AddWithValue("disabled", disabled);
        command.Parameters.AddWithValue("id", accountId);
        await command.ExecuteNonQueryAsync();
    }
}
