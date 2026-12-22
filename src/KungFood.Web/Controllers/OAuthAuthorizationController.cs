using System.Collections.Immutable;
using System.Security.Claims;
using System.Text.Json;
using KungFood.Application.OAuth;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.OAuth;
using KungFood.Web.Auth;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Wolverine;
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
    IOpenIddictAuthorizationManager authorizations,
    IMessageBus bus,
    TimeProvider clock
) : ControllerBase
{
    /// <summary>Starts or finishes a client's request to connect.</summary>
    /// <response code="302">To the consent page, or to the client's redirect address with a code or an error.</response>
    [HttpGet(Name = "AuthorizeOAuthClient")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest()!;
        var binding = OAuthConsentTickets.ComputeBinding(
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

        var subject = User.GetAccountId().ToString();
        var granted = answer.Scopes.ToImmutableArray();
        var identity = new ClaimsIdentity("KungFood", Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, subject);
        identity.SetClaim(OAuthClaims.Household, answer.HouseholdId.ToString());
        identity.SetClaim(OAuthClaims.Permissions, answer.Permissions.ToString());
        identity.SetScopes(granted);
        identity.SetResources(settings.Resource);
        identity.SetDestinations(GetClaimDestinations);

        var client = (await applications.FindByClientIdAsync(request.ClientId!))!;
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applications.GetIdAsync(client),
            Principal = new ClaimsPrincipal(identity),
            Status = Statuses.Valid,
            Subject = subject,
            Type = AuthorizationTypes.Permanent,
            CreationDate = clock.GetUtcNow(),
        };
        descriptor.Scopes.UnionWith(granted);
        descriptor.Properties[OAuthGrantProperties.Household] = JsonSerializer.SerializeToElement(
            answer.HouseholdId.ToString()
        );
        descriptor.Properties[OAuthGrantProperties.Permissions] = JsonSerializer.SerializeToElement(
            answer.Permissions
        );
        var authorizationId = await authorizations.GetIdAsync(
            await authorizations.CreateAsync(descriptor)
        );
        identity.SetAuthorizationId(authorizationId);
        await bus.InvokeAsync(
            new EndEarlierOAuthConnections(
                User.GetAccountId(),
                request.ClientId!,
                answer.HouseholdId,
                Guid.Parse(authorizationId!)
            ),
            HttpContext.RequestAborted
        );

        return SignIn(
            new ClaimsPrincipal(identity),
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }

    internal static IEnumerable<string> GetClaimDestinations(Claim claim) =>
        claim.Type is Claims.Subject or OAuthClaims.Household or OAuthClaims.Permissions
            ? [Destinations.AccessToken]
            : [];
}
