using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Http;

namespace KungFood.Web.Tests;

// The edge tests have no database for OpenIddict's validation to read; no request in them carries an OAuth token.
// The reading of one is tested on the real system, in KungFood.Integration.Tests/OAuth.
internal sealed class NoOAuthAccessTokens : IOAuthAccessTokens
{
    public Task<OAuthAccess?> ReadAsync(HttpContext context) => Task.FromResult<OAuthAccess?>(null);
}
