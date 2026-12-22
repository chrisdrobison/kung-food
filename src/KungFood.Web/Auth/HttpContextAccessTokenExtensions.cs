using KungFood.Application.Recipes;

namespace KungFood.Web.Auth;

internal static class HttpContextAccessTokenExtensions
{
    /// <summary>Reads which access token this <c>/mcp</c> request was made with, by id and name.</summary>
    public static AssistantSource GetAssistantSource(this HttpContext context) =>
        context.User.FindFirst(AccessTokenAuthenticationHandler.TokenIdClaim)?.Value is { } id
        && Guid.TryParse(id, out var tokenId)
            ? new AssistantSource(
                tokenId,
                context.User.FindFirst(AccessTokenAuthenticationHandler.TokenNameClaim)?.Value ?? ""
            )
            : throw new InvalidOperationException("The request was not made with an access token.");
}
