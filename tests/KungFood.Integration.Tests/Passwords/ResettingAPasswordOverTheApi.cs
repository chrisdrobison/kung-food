using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;

namespace KungFood.Integration.Tests.Passwords;

// One journey over the real API, the real Mailpit and a real session: what the bus tests in Accounts/ResettingAPassword and the
// edge tests in KungFood.Web.Tests cannot show together. The link points at the page the API's public origin names.
public class ResettingAPasswordOverTheApi
{
    private const string Old = "correct horse battery";
    private const string Fresh = "a brand new password";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_link_from_the_mail_sets_a_new_password_that_signs_in_while_the_old_one_does_not()
    {
        using var inbox = new MailpitInbox(System.App.GetEndpoint("mailpit", "inbox"));
        using var browser = new Browser(System.App.GetEndpoint("web", "http"));
        var email = MailpitInbox.NewAddress();
        await Register(browser, email);
        var providers = await (
            await browser.Get("/api/auth/providers")
        ).Content.ReadFromJsonAsync<JsonElement>();

        var asked = await browser.Post("/api/auth/password/reset/request", new { email });
        var link = (await inbox.WaitForMailTo(email)).Single().FirstLink();
        var token = link[(link.IndexOf('#') + 1)..];
        var tooShort = await Reset(browser, token, "too short");
        var reset = await Reset(browser, token, Fresh);

        using var other = new Browser(System.App.GetEndpoint("web", "http"));
        var viaOld = await SignIn(other, email, Old);
        var viaNew = await SignIn(other, email, Fresh);
        var again = await Reset(other, token, "yet another password");
        await Assert.That(providers.GetProperty("passwordReset").GetBoolean()).IsTrue();
        await Assert.That(asked.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert
            .That(link)
            .StartsWith(
                $"{System.App.GetEndpoint("web", "http").ToString().TrimEnd('/')}/reset-password#"
            );
        await Assert.That(token.Length).IsEqualTo(43);
        await Assert.That(tooShort.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(reset.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(reset.Headers.Contains("Set-Cookie")).IsFalse();
        await Assert.That(viaOld.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(viaNew.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static async Task Register(Browser browser, string email)
    {
        var response = await browser.Post(
            "/api/auth/register/password",
            new
            {
                email,
                displayName = "Ana",
                password = Old,
            }
        );
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> Reset(
        Browser browser,
        string token,
        string newPassword
    ) => browser.Post("/api/auth/password/reset", new { token, newPassword });

    private static Task<HttpResponseMessage> SignIn(
        Browser browser,
        string email,
        string password
    ) => browser.Post("/api/auth/sign-in/password", new { email, password });
}
