using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Invitations;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Invitations to a household, managed by its owners.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/invitations")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class HouseholdInvitationsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Invites someone to the household.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="201">The invitation and its token. The token is shown only here, and works for seven days or until it is used.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPost(Name = "CreateInvitation")]
    [ProducesResponseType<CreatedInvitation>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CreatedInvitation>> Create(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var created = await bus.InvokeAsync<Result<IssuedInvitation>>(
            new CreateInvitation(HttpContext.GetCaller()),
            cancellationToken
        );
        return created.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, created.Value.ToCreated())
            : ToRefusal(created);
    }

    /// <summary>Lists the invitations that have not been used, revoked or expired.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The open invitations, oldest first, without their tokens.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "ListInvitations")]
    [ProducesResponseType<IReadOnlyList<InvitationSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<InvitationSummary>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(HttpContext.GetCaller()),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<InvitationSummary>)[.. listed.Value.Select(i => i.ToSummary())])
            : ToRefusal(listed);
    }

    /// <summary>Withdraws an invitation, so its token stops working.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="invitationId">The invitation's id.</param>
    /// <response code="204">The invitation is revoked.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or it has no open invitation with that id.</response>
    [HttpDelete("{invitationId:guid}", Name = "RevokeInvitation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Revoke(
        Guid householdId,
        Guid invitationId,
        CancellationToken cancellationToken
    )
    {
        var revoked = await bus.InvokeAsync<Result>(
            new RevokeInvitation(HttpContext.GetCaller(), invitationId),
            cancellationToken
        );
        return revoked.IsSuccess ? NoContent() : ToRefusal(revoked);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            NotAnOwner => StatusCode(
                Problems.OwnerOnly.Status,
                Problems.OwnerOnly.CreateProblemDetails(
                    "Only an owner of the household may manage its invitations."
                )
            ),
            NoSuchInvitation => StatusCode(
                Problems.NoSuchInvitation.Status,
                Problems.NoSuchInvitation.CreateProblemDetails(
                    "The household has no open invitation with that id."
                )
            ),
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.CreateProblemDetails(Problems.NoSuchHouseholdDetail)
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
