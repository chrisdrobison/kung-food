using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Domain.OAuth;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Wolverine;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>
/// Loads a client from its metadata document before OpenIddict looks it up, and refuses any other client. A stored client stands in when
/// its host is briefly unavailable (ADR 0080).
/// </summary>
internal sealed class ClientMetadataHandler(
    IMessageBus bus,
    ClientRegistration registration,
    IOpenIddictApplicationManager applications
) : IOpenIddictServerHandler<OpenIddictServerEvents.ProcessAuthenticationContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.ProcessAuthenticationContext context)
    {
        if (context.ClientId is not { Length: > 0 } clientId)
            return;

        var found = await bus.InvokeAsync<Result<ClientMetadataDocument>>(
            new LookUpOAuthClient(clientId),
            context.CancellationToken
        );
        if (found.IsSuccess)
        {
            if (await registration.EnsureClientAsync(found.Value, context.CancellationToken))
                return;
        }
        else if (
            context.EndpointType
                is OpenIddictServerEndpointType.Token
                    or OpenIddictServerEndpointType.Revocation
            && found.Errors[0] is OAuthClientNotAccepted { Failure: var failure }
            && ClientMetadataTolerance.StoredClientMayStandIn(failure)
            && await applications.FindByClientIdAsync(clientId, context.CancellationToken)
                is not null
        )
            return;

        context.Reject(Errors.InvalidClient, "The client is not known to this server.");
    }
}
