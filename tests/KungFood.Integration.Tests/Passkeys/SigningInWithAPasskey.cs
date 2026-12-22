using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests.Passkeys;

public class SigningInWithAPasskey
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_new_visitor_who_registers_a_passkey_is_signed_in_as_the_new_account()
    {
        using var browser = System.CreateBrowser();
        var passkey = new SoftwareAuthenticator();
        var email = CreateEmail();

        var registered = await Register(browser, passkey, email, "Sam Cook");
        var me = await browser.Get("/api/auth/me");

        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await me.Content.ReadFromJsonAsync<AccountBody>()).IsEqualTo(registered);
        await Assert.That(registered.Email).IsEqualTo(email);
        await Assert.That(registered.DisplayName).IsEqualTo("Sam Cook");
    }

    [Test]
    public async Task A_registered_account_keeps_the_email_in_lower_case_and_the_name_without_padding()
    {
        using var browser = System.CreateBrowser();

        var unique = Guid.NewGuid().ToString("N");

        var registered = await Register(
            browser,
            new SoftwareAuthenticator(),
            $"  Sam.{unique}@Example.COM ",
            "  Sam  "
        );

        await Assert.That(registered.Email).IsEqualTo($"sam.{unique}@example.com");
        await Assert.That(registered.DisplayName).IsEqualTo("Sam");
    }

    [Test]
    public async Task The_session_cookie_is_http_only_secure_and_same_site_lax()
    {
        using var browser = System.CreateBrowser();

        await Register(browser, new SoftwareAuthenticator(), CreateEmail(), "Sam");
        var session = browser.LastSetCookies.Single(c => c.StartsWith("kf.session="));

        await Assert.That(session).Contains("httponly", StringComparison.OrdinalIgnoreCase);
        await Assert.That(session).Contains("secure", StringComparison.OrdinalIgnoreCase);
        await Assert.That(session).Contains("samesite=lax", StringComparison.OrdinalIgnoreCase);
    }

    [Test]
    public async Task Signing_out_ends_the_session()
    {
        using var browser = System.CreateBrowser();
        await Register(browser, new SoftwareAuthenticator(), CreateEmail(), "Sam");

        var signOut = await browser.Post("/api/auth/sign-out");
        var me = await browser.Get("/api/auth/me");

        await Assert.That(signOut.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_registered_user_signing_in_on_a_second_visit_with_the_same_passkey_is_the_same_account()
    {
        var passkey = new SoftwareAuthenticator();
        using var firstVisit = System.CreateBrowser();
        var registered = await Register(firstVisit, passkey, CreateEmail(), "Sam Cook");
        await firstVisit.Post("/api/auth/sign-out");

        using var secondVisit = System.CreateBrowser();
        var signedIn = await SignIn(secondVisit, passkey);
        var me = await secondVisit.Get("/api/auth/me");

        await Assert.That(signedIn).IsEqualTo(registered);
        await Assert.That(await me.Content.ReadFromJsonAsync<AccountBody>()).IsEqualTo(registered);
    }

    [Test]
    public async Task Signing_in_asks_for_no_email_and_offers_options_for_any_passkey()
    {
        using var browser = System.CreateBrowser();

        var begin = await browser.Post("/api/auth/sign-in/begin");
        var options = await begin.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(options.GetProperty("rpId").GetString()).IsEqualTo("localhost");
        await Assert
            .That(
                options.TryGetProperty("allowCredentials", out var allowed)
                    ? allowed.GetArrayLength()
                    : 0
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_signed_out_request_for_the_signed_in_account_is_refused()
    {
        using var browser = System.CreateBrowser();

        var me = await browser.Get("/api/auth/me");

        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_write_to_the_api_without_the_request_header_is_a_bad_request()
    {
        using var browser = System.CreateBrowser();

        var response = await browser.Post("/api/auth/sign-in/begin", withRequestHeader: false);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Registering_a_second_account_with_an_email_already_in_use_is_refused_whatever_its_case()
    {
        var email = CreateEmail();
        using var first = System.CreateBrowser();
        await Register(first, new SoftwareAuthenticator(), email, "Sam");

        using var second = System.CreateBrowser();
        var begin = await second.Post(
            "/api/auth/register/begin",
            new { email = email.ToUpperInvariant(), displayName = "Other Sam" }
        );

        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await AssertProblem(begin, "email-taken");
    }

    [Test]
    public async Task A_registration_begun_before_someone_else_took_the_email_is_refused_when_it_finishes()
    {
        var email = CreateEmail();
        using var first = System.CreateBrowser();
        using var second = System.CreateBrowser();
        var firstPasskey = new SoftwareAuthenticator();
        var secondPasskey = new SoftwareAuthenticator();
        var firstOptions = await BeginRegistration(first, email, "First");
        var secondOptions = await BeginRegistration(second, email, "Second");

        var firstFinish = await first.Post(
            "/api/auth/register/finish",
            firstPasskey.Register(firstOptions, first.Origin)
        );
        var secondFinish = await second.Post(
            "/api/auth/register/finish",
            secondPasskey.Register(secondOptions, second.Origin)
        );

        await Assert.That(firstFinish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(secondFinish.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    [Arguments("", "Sam", "email-invalid")]
    [Arguments("not-an-email", "Sam", "email-invalid")]
    [Arguments("sam@example.com", "  ", "display-name-missing")]
    public async Task Registering_with_unusable_details_is_refused_before_any_passkey_is_offered(
        string email,
        string displayName,
        string error
    )
    {
        using var browser = System.CreateBrowser();

        var begin = await browser.Post("/api/auth/register/begin", new { email, displayName });

        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblem(begin, error);
    }

    [Test]
    public async Task A_registration_whose_passkey_was_made_for_another_site_is_refused_and_creates_no_account()
    {
        var email = CreateEmail();
        using var browser = System.CreateBrowser();
        var options = await BeginRegistration(browser, email, "Sam");

        var finish = await browser.Post(
            "/api/auth/register/finish",
            new SoftwareAuthenticator().Register(options, "https://evil.example")
        );
        var me = await browser.Get("/api/auth/me");
        using var retry = System.CreateBrowser();
        var again = await retry.Post(
            "/api/auth/register/begin",
            new { email, displayName = "Sam" }
        );

        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblem(finish, "passkey-rejected");
        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Finishing_a_registration_that_was_never_begun_is_refused()
    {
        using var browser = System.CreateBrowser();
        using var other = System.CreateBrowser();
        var options = await BeginRegistration(other, CreateEmail(), "Sam");

        var finish = await browser.Post(
            "/api/auth/register/finish",
            new SoftwareAuthenticator().Register(options, browser.Origin)
        );

        await Assert.That((int)finish.StatusCode).IsBetween(400, 499);
        await Assert
            .That((await browser.Get("/api/auth/me")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Finishing_a_sign_in_that_was_never_begun_is_refused()
    {
        var passkey = await RegisterPasskeyAsync();
        using var browser = System.CreateBrowser();
        using var other = System.CreateBrowser();
        var options = await BeginSignIn(other);

        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(options, browser.Origin)
        );

        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await AssertProblem(finish, "sign-in-failed");
    }

    [Test]
    public async Task An_assertion_with_a_tampered_signature_is_refused()
    {
        var passkey = await RegisterPasskeyAsync();
        using var browser = System.CreateBrowser();
        var options = await BeginSignIn(browser);

        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(options, browser.Origin, assertion =>
            {
                var response = assertion["response"]!;
                var signature = SoftwareAuthenticator.FromBase64Url(
                    response["signature"]!.GetValue<string>()
                );
                signature[^1] ^= 0xFF;
                response["signature"] = SoftwareAuthenticator.ToBase64Url(signature);
            })
        );

        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That((await browser.Get("/api/auth/me")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_assertion_made_for_another_origin_is_refused()
    {
        var passkey = await RegisterPasskeyAsync();
        using var browser = System.CreateBrowser();
        var options = await BeginSignIn(browser);

        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(options, "https://evil.example")
        );

        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_assertion_from_a_passkey_the_system_never_registered_is_refused()
    {
        using var browser = System.CreateBrowser();
        var options = await BeginSignIn(browser);

        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            new SoftwareAuthenticator().SignIn(options, browser.Origin)
        );

        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_assertion_replayed_against_a_later_sign_in_is_refused()
    {
        var passkey = await RegisterPasskeyAsync();
        using var browser = System.CreateBrowser();
        var assertion = passkey.SignIn(await BeginSignIn(browser), browser.Origin);
        var first = await browser.Post("/api/auth/sign-in/finish", assertion);
        await browser.Post("/api/auth/sign-out");

        await BeginSignIn(browser);
        var replay = await browser.Post("/api/auth/sign-in/finish", assertion);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(replay.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That((await browser.Get("/api/auth/me")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_assertion_replayed_with_the_original_challenge_cookie_is_refused()
    {
        var passkey = await RegisterPasskeyAsync();
        using var browser = System.CreateBrowser();
        var assertion = passkey.SignIn(await BeginSignIn(browser), browser.Origin);
        var challengeCookies = browser.Cookies.ToDictionary();
        await browser.Post("/api/auth/sign-in/finish", assertion);
        await browser.Post("/api/auth/sign-out");

        using var attacker = System.CreateBrowser();
        attacker.SetCookies(challengeCookies);
        var replay = await attacker.Post("/api/auth/sign-in/finish", assertion);

        await Assert.That(replay.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Each_sign_in_advances_the_sign_count_stored_for_the_passkey()
    {
        var passkey = new SoftwareAuthenticator();
        using var first = System.CreateBrowser();
        await Register(first, passkey, CreateEmail(), "Sam");
        var afterRegistering = await GetStoredSignCountAsync(passkey);

        using var second = System.CreateBrowser();
        await SignIn(second, passkey);
        var afterFirstSignIn = await GetStoredSignCountAsync(passkey);
        using var third = System.CreateBrowser();
        await SignIn(third, passkey);
        var afterSecondSignIn = await GetStoredSignCountAsync(passkey);

        await Assert.That(afterFirstSignIn).IsGreaterThan(afterRegistering);
        await Assert.That(afterSecondSignIn).IsGreaterThan(afterFirstSignIn);
    }

    [Test]
    public async Task A_registration_refused_because_the_email_was_taken_leaves_no_account_or_passkey_behind()
    {
        var email = CreateEmail();
        using var first = System.CreateBrowser();
        using var second = System.CreateBrowser();
        var firstPasskey = new SoftwareAuthenticator();
        var secondPasskey = new SoftwareAuthenticator();
        var firstOptions = await BeginRegistration(first, email, "First");
        var secondOptions = await BeginRegistration(second, email, "Second");
        await first.Post(
            "/api/auth/register/finish",
            firstPasskey.Register(firstOptions, first.Origin)
        );

        var secondFinish = await second.Post(
            "/api/auth/register/finish",
            secondPasskey.Register(secondOptions, second.Origin)
        );

        await Assert.That(secondFinish.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"Accounts\" WHERE \"Email\" = @email",
                    ("email", email)
                )
            )
            .IsEqualTo(1);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"AccountPasskeys\" WHERE \"CredentialId\" = @id",
                    ("id", DecodeCredentialId(secondPasskey))
                )
            )
            .IsEqualTo(0);
        await Assert
            .That(
                await Count(
                    "SELECT count(*) FROM \"AccountPasskeys\" WHERE \"CredentialId\" = @id",
                    ("id", DecodeCredentialId(firstPasskey))
                )
            )
            .IsEqualTo(1);
    }

    private static byte[] DecodeCredentialId(SoftwareAuthenticator passkey) =>
        SoftwareAuthenticator.FromBase64Url(passkey.CredentialId);

    private async Task<long> GetStoredSignCountAsync(SoftwareAuthenticator passkey) =>
        await Count(
            "SELECT \"SignCount\" FROM \"AccountPasskeys\" WHERE \"CredentialId\" = @id",
            ("id", DecodeCredentialId(passkey))
        );

    private async Task<long> Count(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static string CreateEmail() => $"sam.{Guid.NewGuid():N}@example.com";

    private async Task<SoftwareAuthenticator> RegisterPasskeyAsync()
    {
        var passkey = new SoftwareAuthenticator();
        using var browser = System.CreateBrowser();
        await Register(browser, passkey, CreateEmail(), "Sam");
        return passkey;
    }

    private static async Task<string> BeginRegistration(
        Browser browser,
        string email,
        string displayName
    )
    {
        var begin = await browser.Post("/api/auth/register/begin", new { email, displayName });
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await begin.Content.ReadAsStringAsync();
    }

    private static async Task<string> BeginSignIn(Browser browser)
    {
        var begin = await browser.Post("/api/auth/sign-in/begin");
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await begin.Content.ReadAsStringAsync();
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
        await Assert
            .That(problem.GetProperty("status").GetInt32())
            .IsEqualTo((int)response.StatusCode);
    }

    private static async Task<AccountBody> Register(
        Browser browser,
        SoftwareAuthenticator passkey,
        string email,
        string displayName
    )
    {
        var options = await BeginRegistration(browser, email, displayName);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(options, browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }

    private static async Task<AccountBody> SignIn(Browser browser, SoftwareAuthenticator passkey)
    {
        var options = await BeginSignIn(browser);
        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(options, browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }
}
