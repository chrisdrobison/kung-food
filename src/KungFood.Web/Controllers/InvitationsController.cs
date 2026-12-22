using FluentResults;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Accepting an invitation, by someone who is not yet a member.</summary>
[ApiController]
[Route("/api/invitations")]
public sealed class InvitationsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Joins the household the token invites the signed-in account to, as a member.</summary>
    /// <param name="request">The token an owner shared.</param>
    /// <response code="200">The household. An account that already belongs gets it too, keeps its role and leaves the invitation open.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">The token is unknown, expired, already used or revoked. The four are the same response.</response>
    [HttpPost("accept", Name = "AcceptInvitation")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<HouseholdDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdDetail>> Accept(
        InvitationToken request,
        CancellationToken cancellationToken
    )
    {
        var accountId = User.GetAccountId();
        var accepted = await bus.InvokeAsync<Result<Household>>(
            new AcceptInvitation(accountId, request.Token),
            cancellationToken
        );
        return accepted.IsSuccess ? Ok(accepted.Value.ToSummary(accountId)) : ToRefusal(accepted);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            InvitationNotUsable => StatusCode(
                Problems.InvitationNotUsable.Status,
                Problems.InvitationNotUsable.CreateProblemDetails(
                    "That invitation cannot be used. It may have expired, been used or been withdrawn."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
