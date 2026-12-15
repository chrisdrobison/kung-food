namespace KungFood.Domain.OAuth;

/// <summary>What a client's metadata document says that the server uses. Every other member of the document is ignored.</summary>
public sealed record ClientMetadataDocument(
    string ClientId,
    string ClientName,
    IReadOnlyList<string> RedirectUris
)
{
    /// <summary>The server's own address for a client that is a native app: every redirect is on a loopback host.</summary>
    public bool AllRedirectsAreLoopback =>
        RedirectUris.All(u => RedirectUriRules.IsLoopback(new Uri(u)));
}
