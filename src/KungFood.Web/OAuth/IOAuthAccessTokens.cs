#pragma warning disable CS1591 // public only so a test can stand in for the reader; not part of the API document

namespace KungFood.Web.OAuth;

/// <summary>Reads the OAuth access token a request carries, if it is a good one issued for <c>/mcp</c>.</summary>
public interface IOAuthAccessTokens
{
    /// <summary>Null when there is no such token, or it is expired, revoked, of a revoked grant or for another audience.</summary>
    Task<OAuthAccess?> ReadAsync(HttpContext context);
}
