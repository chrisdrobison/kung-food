using System.Collections.Immutable;
using System.Security.Claims;
using KungFood.Domain.AccessTokens;
using KungFood.Web.Auth;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.Web.Controllers;

/// <summary>
/// The authorization endpoint of the OAuth server, after OpenIddict has checked the request. Without the member's answer it sends the member to the
/// consent page; with it, it gives the client a code, or sends it the refusal.
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route(OAuthPaths.Authorize)]
[AllowAnonymous]
public sealed class OAuthAuthorizationController(
    OAuthConsentTickets tickets,
    OAuthSettings settings,
    IOpenIddictApplicationManager applications,
    IOpenIddictAuthorizationManager authorizations
) : ControllerBase
{
    /// <summary>Starts or finishes a client's request to connect.</summary>
    /// <response code="302">To the consent page, or to the client's redirect address with a code or an error.</response>
    [HttpGet(Name = "AuthorizeOAuthClient")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest()!;
        var binding = OAuthConsentTickets.BindingOf(
            request.ClientId,
            request.RedirectUri,
            request.CodeChallenge,
            request.Scope,
            request.GetResources()
        );
        var answer = User.FindAccountId() is { } account
            ? tickets.Read(Request.Cookies[OAuthConsentTickets.CookieName], account, binding)
            : null;
        if (answer is null)
            return Redirect(OAuthPaths.Consent + Request.QueryString);

        Response.Cookies.Delete(
            OAuthConsentTickets.CookieName,
            new CookieOptions { Path = OAuthPaths.Authorize }
        );
        if (!answer.Allow)
            return Forbid(
                new AuthenticationProperties(
                    new Dictionary<string, string?>
                    {
                        [OpenIddictServerAspNetCoreConstants.Properties.Error] =
                            Errors.AccessDenied,
                        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                            "The member did not allow it.",
                    }
                ),
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );

        var subject = User.AccountId().ToString();
        var granted = answer.Scopes.ToImmutableArray();
        var identity = new ClaimsIdentity("KungFood", Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, subject);
        identity.SetClaim(OAuthClaims.Household, answer.HouseholdId.ToString());
        identity.SetClaim(OAuthClaims.Permissions, answer.Permissions.ToString());
        identity.SetScopes(granted);
        identity.SetResources(settings.Resource);
        identity.SetDestinations(DestinationsOf);

        var client = (await applications.FindByClientIdAsync(request.ClientId!))!;
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applications.GetIdAsync(client),
            Principal = new ClaimsPrincipal(identity),
            Status = Statuses.Valid,
            Subject = subject,
            Type = AuthorizationTypes.Permanent,
        };
        descriptor.Scopes.UnionWith(granted);
        identity.SetAuthorizationId(
            await authorizations.GetIdAsync(await authorizations.CreateAsync(descriptor))
        );

        return SignIn(
            new ClaimsPrincipal(identity),
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }

    internal static IEnumerable<string> DestinationsOf(Claim claim) =>
        claim.Type is Claims.Subject or OAuthClaims.Household or OAuthClaims.Permissions
            ? [Destinations.AccessToken]
            : [];
}
