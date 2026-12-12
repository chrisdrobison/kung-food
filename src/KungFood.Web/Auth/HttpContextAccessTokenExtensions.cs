using KungFood.Application.Recipes;

namespace KungFood.Web.Auth;

internal static class HttpContextAccessTokenExtensions
{
    /// <summary>The access token this <c>/mcp</c> request was made with, by id and name; the request is authenticated by it, so it is always there.</summary>
    public static AssistantSource AccessToken(this HttpContext context) =>
        context.User.FindFirst(AccessTokenAuthentication.TokenIdClaim)?.Value is { } id
        && Guid.TryParse(id, out var tokenId)
            ? new AssistantSource(
                tokenId,
                context.User.FindFirst(AccessTokenAuthentication.TokenNameClaim)?.Value ?? ""
            )
            : throw new InvalidOperationException("The request was not made with an access token.");
}
