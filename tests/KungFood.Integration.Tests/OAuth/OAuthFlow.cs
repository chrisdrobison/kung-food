using System.Net;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>The steps a client and member take to get tokens.</summary>
internal static class OAuthFlow
{
    public static async Task<string> GetAuthorizationCodeAsync(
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
                query = request.BuildAuthorizeQuery(),
                allow = true,
                householdId = person.Household,
                permissions = permissions.Length == 0 ? ["ChangeShoppingList"] : permissions,
            }
        );
        await Assert.That(decided.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        var second = await person.Browser.Get(request.AuthorizePath);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Redirect);
        var back = OAuthRequest.Parse(second);
        await Assert.That(OAuthRequest.GetParameter(back, "state")).IsEqualTo(request.State);
        return OAuthRequest.GetParameter(back, "code")!;
    }

    public static async Task<(string Access, string Refresh)> ReadTokensAsync(
        HttpResponseMessage response
    )
    {
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var json = await OAuthRequest.ReadJsonAsync(response);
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
        var code = await GetAuthorizationCodeAsync(person, request, permissions);
        return await ReadTokensAsync(
            await person.Browser.Post(
                "/oauth/token",
                request.CreateCodeExchangeForm(code),
                withRequestHeader: false
            )
        );
    }
}
