using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.OAuth;

internal static class OAuthHosting
{
    public static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromHours(1);
    public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);

    /// <summary>OpenIddict's own default, kept on purpose: a refresh that races another by seconds is answered, a replay later is not.</summary>
    public static readonly TimeSpan RefreshReuseLeeway = TimeSpan.FromSeconds(30);

    public static WebApplicationBuilder AddOAuth(this WebApplicationBuilder builder)
    {
        var settings = OAuthSettings.From(builder.Configuration);
        builder.Services.AddSingleton(settings);
        builder.Services.AddScoped<ClientRegistration>();
        builder.Services.AddScoped<IOAuthAccessTokens, OpenIddictAccessTokens>();
        builder.Services.AddSingleton<
            IConfigureOptions<OpenIddictServerOptions>,
            OAuthSigningKeyOptions
        >();
        builder.Services.AddDataProtection();
        builder.Services.AddSingleton<OAuthConsentTickets>();
        builder.Services.AddHostedService<OAuthPruning>();

        builder
            .Services.AddOpenIddict()
            .AddServer(server =>
            {
                server
                    .SetIssuer(new Uri(settings.Issuer))
                    .SetConfigurationEndpointUris(
                        "/.well-known/oauth-authorization-server",
                        "/.well-known/openid-configuration"
                    )
                    .SetAuthorizationEndpointUris(OAuthPaths.Authorize)
                    .SetTokenEndpointUris(OAuthPaths.Token)
                    .SetRevocationEndpointUris(OAuthPaths.Revoke);

                server.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow();
                server.RequireProofKeyForCodeExchange();
                server.Configure(options =>
                    options.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain)
                );

                server.RegisterScopes([.. Domain.OAuth.OAuthScopes.Supported]);
                server.RegisterResources(settings.Resource);
                server.UseReferenceAccessTokens().UseReferenceRefreshTokens();
                server.SetAccessTokenLifetime(AccessTokenLifetime);
                server.SetRefreshTokenLifetime(RefreshTokenLifetime);
                server.SetRefreshTokenReuseLeeway(RefreshReuseLeeway);

                server.AddEncryptionKey(new SymmetricSecurityKey(settings.EncryptionKey));

                // TLS ends at the proxy in front of the app; the issuer is the configured public origin.
                server
                    .UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough()
                    .DisableTransportSecurityRequirement();

                server.AddEventHandler<OpenIddictServerEvents.ProcessAuthenticationContext>(b =>
                    b.UseScopedHandler<ClientIntake>()
                        .SetOrder(OpenIddictServerHandlers.ValidateClientId.Descriptor.Order - 500)
                );
                server.RequireResource().AdvertiseClientMetadataDocuments(settings.Origin);
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.UseAspNetCore();
                validation.EnableTokenEntryValidation();
                validation.EnableAuthorizationEntryValidation();
                validation.AddAudiences(settings.Resource);
            });

        return builder;
    }
}
