using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Domain.OAuth;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Wolverine;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>
/// Runs before OpenIddict looks a client up, on the authorization, token and revocation requests. A client_id that is the address of a
/// metadata document is read through the bus and kept as an application; anything else is refused, since no client is registered by hand.
/// On the token and revocation requests a stored client stands in when its host is briefly unavailable (ADR 0080).
/// </summary>
internal sealed class ClientIntake(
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
            if (await registration.EnsureAsync(found.Value, context.CancellationToken))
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
