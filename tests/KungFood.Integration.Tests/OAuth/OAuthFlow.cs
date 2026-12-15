using System.Net;

namespace KungFood.Integration.Tests.OAuth;

// What a client and a member do to get tokens: the request, the member's answer on the consent endpoint, the code, the token response.
internal static class OAuthFlow
{
    public static async Task<string> CodeAsync(
        OAuthPerson person,
        OAuthRequest request,
        params string[] permissions
    )
    {
        var first = await person.Browser.Get(request.AuthorizePath);
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        await Assert.That(first.Headers.Location!.OriginalString).StartsWith("/consent?");
        var decided = await person.Browser.Post(
            "/api/oauth/consent",
            new
            {
                query = request.Query(),
                allow = true,
                householdId = person.Household,
                permissions = permissions.Length == 0 ? ["ChangeShoppingList"] : permissions,
            }
        );
        await Assert.That(decided.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var second = await person.Browser.Get(request.AuthorizePath);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var back = OAuthRequest.Parse(second);
        await Assert.That(OAuthRequest.Param(back, "state")).IsEqualTo(request.State);
        return OAuthRequest.Param(back, "code")!;
    }

    public static async Task<(string Access, string Refresh)> TokensAsync(
        HttpResponseMessage response
    )
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var json = await OAuthRequest.JsonOf(response);
        return (
            json.GetProperty("access_token").GetString()!,
            json.GetProperty("refresh_token").GetString()!
        );
    }

    public static async Task<(string Access, string Refresh)> ConnectAsync(
        OAuthPerson person,
        OAuthRequest request,
        params string[] permissions
    )
    {
        var code = await CodeAsync(person, request, permissions);
        return await TokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.CodeForm(code),
                withRequestHeader: false
            )
        );
    }
}
