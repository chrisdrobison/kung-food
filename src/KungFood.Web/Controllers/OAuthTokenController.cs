using FluentResults;
using KungFood.Application.OAuth;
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

/// <summary>The token endpoint of the OAuth server, after OpenIddict has checked the code or refresh token, the client and the proof key.</summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route(OAuthPaths.Token)]
[AllowAnonymous]
public sealed class OAuthTokenController(
    IMessageBus bus,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens
) : ControllerBase
{
    /// <summary>Gives tokens for a code, or new ones for a refresh token.</summary>
    /// <response code="200">The tokens.</response>
    /// <response code="400">The request is refused, in the OAuth error format.</response>
    [HttpPost(Name = "ExchangeOAuthGrant")]
    [Consumes("application/x-www-form-urlencoded")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Exchange(CancellationToken cancellationToken)
    {
        var request = HttpContext.GetOpenIddictServerRequest()!;
        var principal = (
            await HttpContext.AuthenticateAsync(
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            )
        ).Principal!;

        if (request.GetResources().Except(principal.GetResources()).Any())
            return Refuse(Errors.InvalidTarget, "The resource is not the one that was granted.");

        if (
            !Guid.TryParse(principal.GetClaim(Claims.Subject), out var account)
            || !Guid.TryParse(principal.GetClaim(OAuthClaims.Household), out var household)
            || (
                await bus.InvokeAsync<Result>(
                    new CheckOAuthGrant(account, household),
                    cancellationToken
                )
            ).IsFailed
        )
        {
            await RevokeAsync(principal);
            return Refuse(Errors.InvalidGrant, "The member no longer belongs to the household.");
        }

        principal.SetDestinations(OAuthAuthorizationController.GetClaimDestinations);
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private async Task RevokeAsync(System.Security.Claims.ClaimsPrincipal principal)
    {
        if (principal.GetAuthorizationId() is not { } id)
            return;
        if (await authorizations.FindByIdAsync(id) is { } authorization)
            await authorizations.TryRevokeAsync(authorization);
        await tokens.RevokeByAuthorizationIdAsync(id);
    }

    private ForbidResult Refuse(string error, string description) =>
        Forbid(
            new AuthenticationProperties(
                new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
                }
            ),
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
}
