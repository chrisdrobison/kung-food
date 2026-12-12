namespace KungFood.Web.Auth;

/// <summary>The authorization policy for <c>/mcp</c>: an access token in the <c>Authorization</c> header, and never the session cookie.</summary>
internal static class McpAccessPolicy
{
    public const string Name = "McpAccess";
}
