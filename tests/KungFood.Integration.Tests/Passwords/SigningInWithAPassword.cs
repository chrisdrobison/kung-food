using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Passkeys;
using Npgsql;

namespace KungFood.Integration.Tests.Passwords;

// The real API with real hashing and the session cookie. What each answer means is tested in KungFood.Web.Tests;
// the stored side of every rule, and the lock ending fifteen minutes later, on Postgres in Accounts/PasswordsOfAnAccount.
public class SigningInWithAPassword
{
    private const string Password = "correct horse battery";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_new_visitor_who_registers_with_a_password_is_signed_in_with_a_session_cookie()
    {
        using var browser = NewBrowser();
        var email = NewEmail();

        var registered = await Register(browser, email);
        var cookie = browser.LastSetCookies.Single(c => c.StartsWith("kf.session="));
        var me = await browser.Get("/api/auth/me");
        var methods = await Methods(browser);

        await Assert.That(me.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await me.Content.ReadFromJsonAsync<AccountBody>()).IsEqualTo(registered);
        await Assert.That(cookie).Contains("httponly", StringComparison.OrdinalIgnoreCase);
        await Assert.That(cookie).Contains("secure", StringComparison.OrdinalIgnoreCase);
        await Assert.That(methods.GetProperty("password").GetBoolean()).IsTrue();
        await Assert.That(methods.GetProperty("passkeys").GetInt32()).IsEqualTo(0);
        await Assert.That(methods.GetProperty("externalLogins").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task The_password_is_stored_as_a_hash_and_never_as_typed()
    {
        using var browser = NewBrowser();
        var email = NewEmail();
        await Register(browser, email);

        var hash = await StoredHash(email);

        await Assert.That(hash).IsNotEqualTo(Password);
        await Assert.That(hash).DoesNotContain(Password);
    }

    [Test]
    public async Task A_wrong_password_an_unknown_email_and_an_account_with_no_password_answer_alike_and_give_no_session()
    {
        var email = NewEmail();
        using (var first = NewBrowser())
            await Register(first, email);
        var passkeyEmail = await PasskeyAccountEmail();
        using var browser = NewBrowser();

        var wrong = await SignIn(browser, email, "not the password");
        var unknown = await SignIn(browser, NewEmail(), Password);
        var noPassword = await SignIn(browser, passkeyEmail, Password);

        await Assert.That(wrong.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        var body = await wrong.Content.ReadAsStringAsync();
        await Assert.That(await unknown.Content.ReadAsStringAsync()).IsEqualTo(body);
        await Assert.That(await noPassword.Content.ReadAsStringAsync()).IsEqualTo(body);
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(noPassword.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That((await browser.Get("/api/auth/me")).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Five_wrong_passwords_lock_password_sign_in_and_the_right_one_is_refused_but_a_passkey_still_works()
    {
        var passkey = new SoftwareAuthenticator();
        using var browser = NewBrowser();
        var email = NewEmail();
        var registered = await Register(browser, passkey, email);
        var setPassword = await browser.Put("/api/auth/password", new { newPassword = Password });
        using var attacker = NewBrowser();

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            answers.Add((await SignIn(attacker, email, "not the password")).StatusCode);
        var right = await SignIn(attacker, email, Password);
        var viaPasskey = await SignInWithPasskey(passkey);

        await Assert.That(setPassword.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That(answers)
            .IsEquivalentTo([
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.TooManyRequests,
            ]);
        await Assert.That(right.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(viaPasskey.Id).IsEqualTo(registered.Id);
    }

    [Test]
    public async Task Changing_a_password_with_the_right_current_one_leaves_only_the_new_one_signing_in()
    {
        var email = NewEmail();
        using var browser = NewBrowser();
        await Register(browser, email);

        var changed = await browser.Put(
            "/api/auth/password",
            new { currentPassword = Password, newPassword = "a brand new password" }
        );

        using var other = NewBrowser();
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert
            .That((await SignIn(other, email, Password)).StatusCode)
            .IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That((await SignIn(other, email, "a brand new password")).StatusCode)
            .IsEqualTo(HttpStatusCode.OK);
    }

    private async Task<AccountBody> Register(Browser browser, string email)
    {
        var response = await browser.Post(
            "/api/auth/register/password",
            new
            {
                email,
                displayName = "Sam",
                password = Password,
            }
        );
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AccountBody>())!;
    }

    private async Task<AccountBody> Register(
        Browser browser,
        SoftwareAuthenticator passkey,
        string email
    )
    {
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new { email, displayName = "Sam" }
        );
        var options = await begin.Content.ReadAsStringAsync();
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(options, browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }

    private async Task<string> PasskeyAccountEmail()
    {
        var email = NewEmail();
        using var browser = NewBrowser();
        await Register(browser, new SoftwareAuthenticator(), email);
        return email;
    }

    private async Task<AccountBody> SignInWithPasskey(SoftwareAuthenticator passkey)
    {
        using var browser = NewBrowser();
        var begin = await browser.Post("/api/auth/sign-in/begin");
        var options = await begin.Content.ReadAsStringAsync();
        var finish = await browser.Post(
            "/api/auth/sign-in/finish",
            passkey.SignIn(options, browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await finish.Content.ReadFromJsonAsync<AccountBody>())!;
    }

    private static Task<HttpResponseMessage> SignIn(
        Browser browser,
        string email,
        string password
    ) => browser.Post("/api/auth/sign-in/password", new { email, password });

    private static async Task<JsonElement> Methods(Browser browser) =>
        await (
            await browser.Get("/api/auth/sign-in-methods")
        ).Content.ReadFromJsonAsync<JsonElement>();

    private async Task<string> StoredHash(string email)
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT p.\"Hash\" FROM \"AccountPasswords\" p JOIN \"Accounts\" a ON a.\"Id\" = p.\"AccountId\" WHERE a.\"Email\" = @email",
            connection
        );
        command.Parameters.AddWithValue("email", email);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static string NewEmail() => $"sam.{Guid.NewGuid():N}@example.com";
}
