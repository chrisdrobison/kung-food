using KungFood.Domain.OAuth;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KungFood.Web.Controllers;

/// <summary>The document that tells a client at `/mcp` which authorization server to sign in with (RFC 9728).</summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[AllowAnonymous]
public sealed class OAuthProtectedResourceController(OAuthSettings settings) : ControllerBase
{
    /// <summary>The protected resource metadata of `/mcp`, at the path of the resource and at the root.</summary>
    /// <response code="200">The document: the resource, the one authorization server, how a token is sent and the scopes.</response>
    [HttpGet("/.well-known/oauth-protected-resource/mcp", Name = "GetMcpResourceMetadata")]
    [HttpGet("/.well-known/oauth-protected-resource")]
    [Produces("application/json")]
    [ProducesResponseType<ProtectedResourceMetadata>(StatusCodes.Status200OK)]
    public ActionResult<ProtectedResourceMetadata> Get() =>
        new ProtectedResourceMetadata(
            settings.Resource,
            [settings.Issuer],
            ["header"],
            [.. OAuthScopes.Supported.Where(s => s != OAuthScopes.OfflineAccess)]
        );
}
