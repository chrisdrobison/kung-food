#pragma warning disable CS1591 // public only so a controller can return it; not part of the API document

using System.Text.Json.Serialization;

namespace KungFood.Web.OAuth;

/// <summary>The protected resource metadata of RFC 9728 for <c>/mcp</c>.</summary>
public sealed record ProtectedResourceMetadata(
    [property: JsonPropertyName("resource")] string Resource,
    [property: JsonPropertyName("authorization_servers")]
        IReadOnlyList<string> AuthorizationServers,
    [property: JsonPropertyName("bearer_methods_supported")]
        IReadOnlyList<string> BearerMethodsSupported,
    [property: JsonPropertyName("scopes_supported")] IReadOnlyList<string> ScopesSupported
);
