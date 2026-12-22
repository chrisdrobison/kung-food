using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Contracts;
using KungFood.Domain.AccessTokens;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The access tokens a member makes so Claude Code, Claude Desktop or another assistant can read, and with permission change the shopping list of, the household through `/mcp`.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/access-tokens")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class AccessTokensController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the signed-in member's access tokens in this household, newest first.</summary>
    /// <remarks>Only the member's own tokens are listed, and never their secrets.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The member's tokens.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Name = "ListAccessTokens")]
    [ProducesResponseType<IReadOnlyList<AccessTokenDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<AccessTokenDetail>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (IReadOnlyList<AccessTokenDetail>)
                [
                    .. (
                        await bus.InvokeAsync<Result<IReadOnlyList<AccessToken>>>(
                            new ListAccessTokens(HttpContext.GetCaller()),
                            cancellationToken
                        )
                    ).Value.Select(t => t.ToDetail()),
                ]
        );

    /// <summary>Makes an access token.</summary>
    /// <remarks>
    /// The secret is in this answer only. Whoever holds it can read the household's recipes, plan and shopping list as this member
    /// through `/mcp`, until it is revoked; with the permission `ChangeShoppingList` it can also add to, check, uncheck and remove
    /// from the shopping list. The permission and the lifetime are chosen here and cannot be changed; a token stops working when its lifetime ends, as a revoked one does, and never when the lifetime is `Never`. A member has at most 10 in a household.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The token's name, permission and lifetime.</param>
    /// <response code="201">The token, with its secret.</response>
    /// <response code="400">The name is not 1 to 60 characters without control characters (`access-token-name-invalid`), the permission is not known (`access-token-permission-invalid`), the lifetime is not known (`access-token-lifetime-invalid`), or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="409">The member already has 10 tokens in this household (`access-token-limit-reached`).</response>
    [HttpPost(Name = "MakeAccessToken")]
    [ProducesResponseType<CreatedAccessToken>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CreatedAccessToken>> Make(
        Guid householdId,
        NewAccessToken request,
        CancellationToken cancellationToken
    )
    {
        var made = await bus.InvokeAsync<Result<IssuedAccessToken>>(
            new CreateAccessToken(
                HttpContext.GetCaller(),
                request.Name,
                request.Permissions.ToDomain(),
                request.Lifetime.ToLifetime()
            ),
            cancellationToken
        );
        return made.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, made.Value.ToMade())
            : ToRefusal(made);
    }

    /// <summary>Revokes one of the member's own access tokens; it stops working at once.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="tokenId">The token's id.</param>
    /// <response code="204">The token is revoked.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the member has no such token (`no-such-access-token`). Another member's token reads the same.</response>
    [HttpDelete("{tokenId:guid}", Name = "RevokeAccessToken")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Revoke(
        Guid householdId,
        Guid tokenId,
        CancellationToken cancellationToken
    )
    {
        var revoked = await bus.InvokeAsync<Result>(
            new RevokeAccessToken(HttpContext.GetCaller(), tokenId),
            cancellationToken
        );
        return revoked.IsSuccess ? NoContent() : ToRefusal(revoked);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            AccessTokenNameInvalid => StatusCode(
                Problems.AccessTokenNameInvalid.Status,
                Problems.AccessTokenNameInvalid.CreateProblemDetails(
                    "A token's name is 1 to 60 characters with no control characters."
                )
            ),
            AccessTokenPermissionInvalid => StatusCode(
                Problems.AccessTokenPermissionInvalid.Status,
                Problems.AccessTokenPermissionInvalid.CreateProblemDetails(
                    "A token's permissions are any of ChangeShoppingList, ChangeWeekPlan, ChangeRecipes and ChangeCookLog, each once."
                )
            ),
            AccessTokenLifetimeInvalid => StatusCode(
                Problems.AccessTokenLifetimeInvalid.Status,
                Problems.AccessTokenLifetimeInvalid.CreateProblemDetails(
                    "A token's lifetime is one of Days30, Days90, Year and Never."
                )
            ),
            AccessTokenLimitReached => StatusCode(
                Problems.AccessTokenLimitReached.Status,
                Problems.AccessTokenLimitReached.CreateProblemDetails(
                    "You have 10 access tokens in this household. Revoke one you no longer use."
                )
            ),
            NoSuchAccessToken => StatusCode(
                Problems.NoSuchAccessToken.Status,
                Problems.NoSuchAccessToken.CreateProblemDetails(
                    "You have no access token with that id."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
