using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Households;
using KungFood.Contracts;
using KungFood.Domain.Eaters;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Everyone who eats in a household: its members, and eaters such as children who have no login.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/eaters")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class EatersController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists everyone who eats in the household.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The members, owners first, then the eaters with no login by name.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "ListEaters")]
    [ProducesResponseType<IReadOnlyList<EaterSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<EaterSummary>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Eater>>>(
            new ListEaters(HttpContext.Caller()),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<EaterSummary>)[.. listed.Value.Select(e => e.ToSummary())])
            : Refused(listed);
    }

    /// <summary>Reads one eater.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="eaterId">The eater's id. A member's is their account id.</param>
    /// <response code="200">The eater.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household or eater in it.</response>
    [HttpGet("{eaterId:guid}", Name = "GetEater")]
    [ProducesResponseType<EaterSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<EaterSummary>> Get(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Eater>>(
            new GetEater(HttpContext.Caller(), eaterId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToSummary()) : Refused(read);
    }

    /// <summary>Adds an eater with no login, such as a child.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The eater's name and dietary flags.</param>
    /// <response code="201">The new eater. They have no account.</response>
    /// <response code="400">The name is empty or too long, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPost(Name = "AddEater")]
    [ProducesResponseType<EaterSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<EaterSummary>> Add(
        Guid householdId,
        NewEater request,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result<Eater>>(
            new AddEater(HttpContext.Caller(), request.Name ?? "", request.DietaryFlags.ToDomain()),
            cancellationToken
        );
        return added.IsSuccess
            ? CreatedAtRoute(
                "GetEater",
                new { householdId, eaterId = added.Value.Id },
                added.Value.ToSummary()
            )
            : Refused(added);
    }

    /// <summary>Replaces an eater's name and dietary flags.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="eaterId">The eater's id. A member's is their account id.</param>
    /// <param name="request">What the eater becomes.</param>
    /// <response code="200">The eater as changed.</response>
    /// <response code="400">The name is empty or too long, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household or eater in it.</response>
    /// <response code="409">The eater is a member and the name is not their display name.</response>
    [HttpPut("{eaterId:guid}", Name = "UpdateEater")]
    [ProducesResponseType<EaterSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<EaterSummary>> Update(
        Guid householdId,
        Guid eaterId,
        EaterChanges request,
        CancellationToken cancellationToken
    )
    {
        var updated = await bus.InvokeAsync<Result<Eater>>(
            new UpdateEater(
                HttpContext.Caller(),
                eaterId,
                request.Name ?? "",
                request.DietaryFlags.ToDomain()
            ),
            cancellationToken
        );
        return updated.IsSuccess ? Ok(updated.Value.ToSummary()) : Refused(updated);
    }

    /// <summary>Removes an eater who has no login.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="eaterId">The eater's id.</param>
    /// <response code="204">The eater is gone.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household or eater in it.</response>
    /// <response code="409">The eater is a member, who stays an eater while they are in the household.</response>
    [HttpDelete("{eaterId:guid}", Name = "RemoveEater")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> Remove(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken
    )
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemoveEater(HttpContext.Caller(), eaterId),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : Refused(removed);
    }

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            EaterNameMissing => StatusCode(
                Problems.EaterNameMissing.Status,
                Problems.EaterNameMissing.Refusing("An eater needs a name.")
            ),
            EaterNameTooLong refusal => StatusCode(
                Problems.EaterNameTooLong.Status,
                Problems.EaterNameTooLong.Refusing(
                    $"An eater's name is at most {refusal.Limit} characters."
                )
            ),
            NoSuchEater => StatusCode(
                Problems.NoSuchEater.Status,
                Problems.NoSuchEater.Refusing("There is no eater with that id in this household.")
            ),
            EaterIsAMember => StatusCode(
                Problems.EaterIsAMember.Status,
                Problems.EaterIsAMember.Refusing(
                    "The eater is a member of the household, so their name is their display name and they cannot be removed here."
                )
            ),
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.Refusing(Problems.NoSuchHouseholdDetail)
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
