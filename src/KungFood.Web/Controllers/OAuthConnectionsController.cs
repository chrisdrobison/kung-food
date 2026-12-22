using FluentResults;
using KungFood.Application.OAuth;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The apps a member allowed to use a household through `/mcp` by signing in, which the member can end.</summary>
[ApiController]
[Route("/api/oauth/connections")]
[Authorize(Policy = SignedInPolicy.Name)]
public sealed class OAuthConnectionsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the signed-in member's own connections, newest first.</summary>
    /// <remarks>One per app and household, in every household the member allowed an app in. Never a token.</remarks>
    /// <response code="200">The member's connections.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpGet(Name = "ListOAuthConnections")]
    [ProducesResponseType<IReadOnlyList<OAuthConnectionDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<OAuthConnectionDetail>>> List(
        CancellationToken cancellationToken
    ) =>
        Ok(
            (IReadOnlyList<OAuthConnectionDetail>)
                [
                    .. (
                        await bus.InvokeAsync<Result<IReadOnlyList<OAuthConnectionWithHousehold>>>(
                            new ListOAuthConnections(User.GetAccountId()),
                            cancellationToken
                        )
                    ).Value.Select(l => l.ToDetail()),
                ]
        );

    /// <summary>Ends one of the member's own connections.</summary>
    /// <remarks>The app's tokens, and those of every earlier consent of the same app in the same household, stop working at once, and its refresh token is refused.</remarks>
    /// <param name="connectionId">The connection's id.</param>
    /// <response code="204">The connection is ended.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">The member has no such connection (`no-such-oauth-connection`). Another member's reads the same.</response>
    [HttpDelete("{connectionId:guid}", Name = "EndOAuthConnection")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> End(Guid connectionId, CancellationToken cancellationToken)
    {
        var ended = await bus.InvokeAsync<Result>(
            new EndOAuthConnection(User.GetAccountId(), connectionId),
            cancellationToken
        );
        return ended.IsSuccess
            ? NoContent()
            : NotFound(
                Problems.NoSuchOAuthConnection.CreateProblemDetails(
                    "You have no connection with that id."
                )
            );
    }
}
