using OpenIddict.Server;

namespace KungFood.Web.OAuth;

/// <summary>
/// What the metadata document says that OpenIddict does not: clients are known by their metadata documents and need no secret, and the endpoints are
/// on the public origin, not on whatever host the request reached (a proxy sits in front).
/// </summary>
internal static class ClientMetadataAdvertisement
{
    public static OpenIddictServerBuilder AdvertiseClientMetadataDocuments(
        this OpenIddictServerBuilder server,
        string origin
    ) =>
        server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(b =>
            b.UseInlineHandler(context =>
                {
                    context.AuthorizationEndpoint = new Uri(origin + OAuthPaths.Authorize);
                    context.TokenEndpoint = new Uri(origin + OAuthPaths.Token);
                    context.RevocationEndpoint = new Uri(origin + OAuthPaths.Revoke);
                    context.Metadata["client_id_metadata_document_supported"] = true;
                    context.TokenEndpointAuthenticationMethods.Clear();
                    context.TokenEndpointAuthenticationMethods.Add("none");
                    context.RevocationEndpointAuthenticationMethods.Clear();
                    context.RevocationEndpointAuthenticationMethods.Add("none");
                    context.JsonWebKeySetEndpoint = null;
                    return default;
                })
                .SetOrder(int.MaxValue - 10)
        );
}
