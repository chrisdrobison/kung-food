using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

/// <summary>Rejects authorization and token requests that name no resource.</summary>
internal static class RequireResourceHandler
{
    public static OpenIddictServerBuilder RequireResource(this OpenIddictServerBuilder server)
    {
        server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(b =>
            b.UseInlineHandler(context => Require(context))
                .SetOrder(
                    OpenIddictServerHandlers.Authentication.ValidateResources.Descriptor.Order - 1
                )
        );
        server.AddEventHandler<OpenIddictServerEvents.ValidateTokenRequestContext>(b =>
            b.UseInlineHandler(context => Require(context))
                .SetOrder(OpenIddictServerHandlers.Exchange.ValidateResources.Descriptor.Order - 1)
        );
        return server;
    }

    private static ValueTask Require(OpenIddictServerEvents.BaseValidatingContext context)
    {
        if (!(context.Transaction.Request?.GetResources().Any() ?? false))
            context.Reject(Errors.InvalidTarget, "The resource parameter is required.");
        return default;
    }
}
