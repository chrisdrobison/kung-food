using System.Net;
using System.Net.Http.Json;
using KungFood.Integration.Tests.Households;

namespace KungFood.Integration.Tests.Passkeys;

/// <summary>Account steps a test takes in a browser.</summary>
internal static class BrowserAccounts
{
    /// <summary>Registers an account with a passkey, which signs the browser in.</summary>
    public static async Task RegisterWithPasskeyAsync(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
                displayName,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    /// <summary>Reads the id of the signed-in account's only household.</summary>
    public static async Task<Guid> GetHouseholdIdAsync(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }
}
