using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace KungFood.Web.Auth;

internal static class GoogleHosting
{
    // Authorization code flow with PKCE. The handler checks state, nonce, issuer, audience and signature.
    public static AuthenticationBuilder AddGoogleSignIn(
        this AuthenticationBuilder authentication,
        GoogleSettings settings
    ) => authentication.AddOpenIdConnect(GoogleSignIn.Scheme, "Google", options =>
        {
            options.Authority = settings.Authority;
            options.RequireHttpsMetadata = !IsLocalHttp(settings.Authority);
            options.ClientId = settings.ClientId;
            options.ClientSecret = settings.ClientSecret;
            options.ResponseType = "code";
            options.ResponseMode = "query";
            options.UsePkce = true;
            options.CallbackPath = GoogleSignIn.CallbackPath;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.Prompt = "select_account";
            options.MapInboundClaims = false;
            options.SaveTokens = false;
            options.GetClaimsFromUserInfoEndpoint = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");

            // The callback is a top-level GET from Google, so Lax cookies come back with it.
            foreach (var cookie in new[] { options.CorrelationCookie, options.NonceCookie })
            {
                cookie.SameSite = SameSiteMode.Lax;
                cookie.SecurePolicy = CookieSecurePolicy.Always;
                cookie.HttpOnly = true;
            }
            options.CorrelationCookie.Name = "kf.google.correlation";
            options.NonceCookie.Name = "kf.google.nonce";

            options.Events.OnRedirectToIdentityProvider = context =>
            {
                if (context.Properties.Items.TryGetValue(GoogleSignIn.LoginHintItem, out var hint))
                {
                    context.ProtocolMessage.Prompt = "select_account";
                    context.ProtocolMessage.LoginHint = hint;
                }
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = async context =>
            {
                context
                    .HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("KungFood.Web.Auth.Google")
                    .LogWarning(context.Failure, "Google sign-in was not completed.");
                context.HandleResponse();
                if (GoogleReturn.IsNavigation(context.Request))
                {
                    var session = await context.HttpContext.AuthenticateAsync(
                        IdentityConstants.ApplicationScheme
                    );
                    var linking = session.Succeeded;
                    context.Response.Redirect(
                        GoogleReturn.PathFor(Problems.ExternalSignInFailed, linking)
                    );
                    return;
                }
                await Problems.ExternalSignInFailed.WriteAsync(
                    context.HttpContext,
                    "Google did not complete the sign-in. Start again."
                );
            };
        });

    private static bool IsLocalHttp(string authority) =>
        Uri.TryCreate(authority, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttp
        && uri.IsLoopback;
}
