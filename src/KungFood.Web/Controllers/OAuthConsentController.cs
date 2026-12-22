using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Households;
using KungFood.Application.OAuth;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The page where a member allows or denies an app that wants to connect, for the authorization endpoint at `/oauth/authorize`.</summary>
[ApiController]
[Route("/api/oauth/consent")]
[Authorize(Policy = SignedInPolicy.Name)]
public sealed class OAuthConsentController(IMessageBus bus, OAuthConsentTickets tickets)
    : ControllerBase
{
    /// <summary>What the member is asked to allow.</summary>
    /// <param name="clientId">The app's `client_id`, the address of its metadata document.</param>
    /// <param name="redirectUri">Where the answer is sent.</param>
    /// <param name="scope">The scopes the app asked for, separated by spaces.</param>
    /// <response code="200">Who is asking, where the answer goes, what was asked for and the member's households.</response>
    /// <response code="400">The app is not accepted (`oauth-client-not-accepted`).</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpGet(Name = "GetOAuthConsent")]
    [ProducesResponseType<OAuthConsentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<OAuthConsentDetail>> Get(
        string clientId,
        string redirectUri,
        string? scope,
        CancellationToken cancellationToken
    )
    {
        var consent = await bus.InvokeAsync<Result<OAuthConsent>>(
            new GetOAuthConsent(User.GetAccountId(), clientId, redirectUri, scope),
            cancellationToken
        );
        return consent.IsSuccess ? Ok(consent.Value.ToDetails()) : RefuseClient();
    }

    /// <summary>Answers an app's request to connect.</summary>
    /// <remarks>
    /// The answer is kept for two minutes in a cookie that only the authorization endpoint reads, for this member and this request.
    /// The page then goes to `/oauth/authorize` again with the same query, which sends the member back to the app.
    /// </remarks>
    /// <param name="answer">The request's query, and allow or deny with the household and permissions.</param>
    /// <response code="204">The answer is kept.</response>
    /// <response code="400">The app is not accepted (`oauth-client-not-accepted`), a permission is not known (`access-token-permission-invalid`), or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household that the member belongs to.</response>
    [HttpPost(Name = "AnswerOAuthConsent")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Answer(
        OAuthConsentAnswer answer,
        CancellationToken cancellationToken
    )
    {
        var query = QueryHelpers.ParseQuery(answer.Query ?? "");
        string? ReadQueryValue(string name) =>
            query.TryGetValue(name, out var v) ? v.ToString() : null;
        if (
            ReadQueryValue("client_id") is not { } clientId
            || ReadQueryValue("redirect_uri") is not { } redirectUri
        )
            return RefuseClient();

        var decided = await bus.InvokeAsync<Result<OAuthDecision>>(
            new DecideOAuthConsent(
                User.GetAccountId(),
                clientId,
                redirectUri,
                ReadQueryValue("scope"),
                answer.Allow,
                answer.HouseholdId,
                answer.Permissions.ToDomain()
            ),
            cancellationToken
        );
        if (decided.IsFailed)
            return decided.Errors[0] switch
            {
                NoSuchHousehold => NotFound(
                    Problems.NoSuchHousehold.CreateProblemDetails(Problems.NoSuchHouseholdDetail)
                ),
                AccessTokenPermissionInvalid => BadRequest(
                    Problems.AccessTokenPermissionInvalid.CreateProblemDetails(
                        "The permissions are any of ChangeShoppingList, ChangeWeekPlan, ChangeRecipes and ChangeCookLog, each once."
                    )
                ),
                _ => RefuseClient(),
            };

        var decision = decided.Value;
        var binding = OAuthConsentTickets.ComputeBinding(
            clientId,
            redirectUri,
            ReadQueryValue("code_challenge"),
            ReadQueryValue("scope"),
            query.TryGetValue("resource", out var resources) ? resources.OfType<string>() : []
        );
        Response.Cookies.Append(
            OAuthConsentTickets.CookieName,
            tickets.Issue(
                User.GetAccountId(),
                binding,
                new OAuthConsentTickets.Answer(
                    decision.Allowed,
                    decision.HouseholdId,
                    (int)decision.Permissions,
                    decision.Scopes
                )
            ),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = OAuthPaths.Authorize,
                MaxAge = OAuthConsentTickets.Lifetime,
            }
        );
        return NoContent();
    }

    private ActionResult RefuseClient() =>
        BadRequest(
            Problems.OAuthClientNotAccepted.CreateProblemDetails(
                "This app cannot be connected. It may be gone, or not one this server accepts."
            )
        );
}
