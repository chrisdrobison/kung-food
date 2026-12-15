using KungFood.Domain.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>
/// Keeps the application row of a client in step with its metadata document. A client is created on first sight and updated when
/// its document changed. One process-wide lock serialises it, and a create that loses a race against another writer is read back and updated.
/// </summary>
internal sealed class ClientRegistration(
    IOpenIddictApplicationManager applications,
    OAuthSettings settings
)
{
    public const int MaxClients = 500;

    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>False when the client could not be kept because the server already knows the most clients it will.</summary>
    public async Task<bool> EnsureAsync(
        ClientMetadataDocument document,
        CancellationToken cancellationToken
    )
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var wanted = Describe(document);
            var existing = await applications.FindByClientIdAsync(
                document.ClientId,
                cancellationToken
            );
            if (existing is null)
            {
                if (await applications.CountAsync(cancellationToken) >= MaxClients)
                    return false;
                try
                {
                    await applications.CreateAsync(wanted, cancellationToken);
                    return true;
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    existing = await applications.FindByClientIdAsync(
                        document.ClientId,
                        cancellationToken
                    );
                    if (existing is null)
                        throw;
                }
            }

            if (await DiffersAsync(existing!, wanted, cancellationToken))
                await applications.UpdateAsync(existing!, wanted, cancellationToken);
            return true;
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<bool> DiffersAsync(
        object existing,
        OpenIddictApplicationDescriptor wanted,
        CancellationToken cancellationToken
    )
    {
        var current = new OpenIddictApplicationDescriptor();
        await applications.PopulateAsync(current, existing, cancellationToken);
        return current.DisplayName != wanted.DisplayName
            || current.ApplicationType != wanted.ApplicationType
            || !current.RedirectUris.SetEquals(wanted.RedirectUris)
            || !current.Permissions.SetEquals(wanted.Permissions);
    }

    private OpenIddictApplicationDescriptor Describe(ClientMetadataDocument document)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = document.ClientId,
            DisplayName = document.ClientName,
            ClientType = ClientTypes.Public,
            ApplicationType = document.AllRedirectsAreLoopback
                ? ApplicationTypes.Native
                : ApplicationTypes.Web,
            ConsentType = ConsentTypes.Explicit,
        };
        foreach (var uri in document.RedirectUris)
            descriptor.RedirectUris.Add(new Uri(uri));
        descriptor.Permissions.UnionWith([
            Permissions.Endpoints.Authorization,
            Permissions.Endpoints.Token,
            Permissions.Endpoints.Revocation,
            Permissions.GrantTypes.AuthorizationCode,
            Permissions.GrantTypes.RefreshToken,
            Permissions.ResponseTypes.Code,
            Permissions.Prefixes.Resource + settings.Resource,
            .. OAuthScopes.Supported.Select(s => Permissions.Prefixes.Scope + s),
        ]);
        return descriptor;
    }
}
