using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Http;

namespace KungFood.Web.Tests;

/// <summary>Reads no OAuth access token from any request.</summary>
internal sealed class NoOAuthAccessTokens : IOAuthAccessTokens
{
    public Task<OAuthAccess?> ReadAsync(HttpContext context) => Task.FromResult<OAuthAccess?>(null);
}
