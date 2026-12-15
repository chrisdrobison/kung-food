using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.OAuth;

// A member signed in with a passkey, in a browser that does not follow redirects, so a test sees every Location the server gives.
internal sealed class OAuthPerson : IDisposable
{
    private OAuthPerson(Browser browser, Guid household)
    {
        Browser = browser;
        Household = household;
    }

    public Browser Browser { get; }

    public Guid Household { get; }

    public static async Task<OAuthPerson> RegisterAsync(RunningSystem system, string name = "Sam")
    {
        var browser = new Browser(system.App.GetEndpoint("web", "http"), followRedirects: false);
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com",
                displayName = name,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            new SoftwareAuthenticator().Register(
                await begin.Content.ReadAsStringAsync(),
                browser.Origin
            )
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var households = await (await browser.Get("/api/households")).Content.ReadFromJsonAsync<
            List<HouseholdBody>
        >();
        return new OAuthPerson(browser, households!.Single().Id);
    }

    public void Dispose() => Browser.Dispose();
}
