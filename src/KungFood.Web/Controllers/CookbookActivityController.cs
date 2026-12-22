using FluentResults;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Cookbooks;
using KungFood.Contracts;
using KungFood.Domain.CookbookActivity;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>What happened in the cookbooks the household has and reads, and what is new for the signed-in person.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/cookbook-activity")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class CookbookActivityController(IMessageBus bus) : ControllerBase
{
    /// <summary>Counts what is new in each cookbook that has activity to show.</summary>
    /// <remarks>The household's own cookbooks that another household reads, and every cookbook it reads. Each count is of the entries the cookbook's activity lists, so it is never more than 50. A count of zero is listed.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">One item for each such cookbook, in no set order.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Name = "CountNewCookbookActivity")]
    [ProducesResponseType<IReadOnlyList<CookbookActivityCountItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<CookbookActivityCountItem>>> Count(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var counted = await bus.InvokeAsync<IReadOnlyList<CookbookActivityCount>>(
            new CountNewCookbookActivity(HttpContext.GetCaller()),
            cancellationToken
        );
        return Ok((IReadOnlyList<CookbookActivityCountItem>)[.. counted.Select(c => c.ToItem())]);
    }

    /// <summary>Reads what happened in a cookbook: recipes added, recipes changed and comments.</summary>
    /// <remarks>
    /// For the household that has the cookbook, everything; for one that reads it, what happened since it accepted the share.
    /// Reading it does not mark it seen. Taking a recipe out hides its entries, and so does deleting a comment.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The newest 50 entries, newest first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the household neither has the cookbook nor reads it.</response>
    [HttpGet("{cookbookId:guid}", Name = "GetCookbookActivity")]
    [ProducesResponseType<CookbookActivityDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CookbookActivityDetail>> Get(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<IReadOnlyList<CookbookActivityEntryView>>>(
            new GetCookbookActivity(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return read.IsSuccess
            ? Ok(new CookbookActivityDetail([.. read.Value.Select(e => e.ToItem())]))
            : ToRefusal(read);
    }

    /// <summary>Marks a cookbook's activity seen by the signed-in person.</summary>
    /// <remarks>Only for them: another member of the household still has it as new.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The time of the newest entry they saw.</param>
    /// <response code="204">Entries up to that time are no longer new for them.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the household neither has the cookbook nor reads it.</response>
    [HttpPut("{cookbookId:guid}/seen", Name = "MarkCookbookActivitySeen")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> MarkSeen(
        Guid householdId,
        Guid cookbookId,
        CookbookActivitySeen request,
        CancellationToken cancellationToken
    )
    {
        var marked = await bus.InvokeAsync<Result>(
            new MarkCookbookActivitySeen(HttpContext.GetCaller(), cookbookId, request.Through),
            cancellationToken
        );
        return marked.IsSuccess ? NoContent() : ToRefusal(marked);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            NoSuchCookbook => StatusCode(
                Problems.NoSuchCookbook.Status,
                Problems.NoSuchCookbook.CreateProblemDetails(
                    "This household has no cookbook with that id and none is shared with it."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
