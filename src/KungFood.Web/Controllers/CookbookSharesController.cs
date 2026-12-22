using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Contracts;
using KungFood.Domain.CookbookSharing;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The household's side of sharing a cookbook: links to it and the households that read it.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/cookbooks/{cookbookId:guid}/shares")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class CookbookSharesController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists who reads a cookbook of the household, and its links not yet used.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The households that read the cookbook, by name, then the links not used and not expired, oldest first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpGet(Name = "ListCookbookShares")]
    [ProducesResponseType<IReadOnlyList<CookbookShareItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<CookbookShareItem>>> List(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<CookbookShareListing>>>(
            new ListCookbookShares(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<CookbookShareItem>)[.. listed.Value.Select(s => s.ToItem())])
            : ToRefusal(listed);
    }

    /// <summary>Makes a link that lets one other household read the cookbook, comment on its recipes, or edit it.</summary>
    /// <remarks>The token is in the answer once and is never stored. The link is `/cookbooks/join#` followed by the token; the part after `#` is not sent to a server when the page is opened. It works once, for seven days. A household that already has the cookbook from another link keeps the role it has, and the link is not used.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">What the household that takes the link may do.</param>
    /// <response code="201">The new link's id, its token and when it stops working.</response>
    /// <response code="400">The request header is missing, or the role is missing or not one of `Viewer`, `Commenter` and `Editor`.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpPost(Name = "CreateCookbookShare")]
    [ProducesResponseType<CreatedCookbookShare>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CreatedCookbookShare>> Create(
        Guid householdId,
        Guid cookbookId,
        NewCookbookShare request,
        CancellationToken cancellationToken
    )
    {
        var created = await bus.InvokeAsync<Result<IssuedCookbookShare>>(
            new CreateCookbookShare(HttpContext.GetCaller(), cookbookId, request.Role.ToDomain()),
            cancellationToken
        );
        return created.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, created.Value.ToCreated())
            : ToRefusal(created);
    }

    /// <summary>Changes what a household that reads the cookbook may do.</summary>
    /// <remarks>It counts from the household's next request. The recipes and their history are not touched.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="shareId">The share's id, from the list.</param>
    /// <param name="request">The new role.</param>
    /// <response code="204">The share has the role.</response>
    /// <response code="400">The request header is missing, or the role is missing or not one of `Viewer`, `Commenter` and `Editor`.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the cookbook has no share with that id.</response>
    [HttpPut("{shareId:guid}", Name = "SetCookbookShareRole")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SetRole(
        Guid householdId,
        Guid cookbookId,
        Guid shareId,
        CookbookShareChanges request,
        CancellationToken cancellationToken
    )
    {
        var changed = await bus.InvokeAsync<Result>(
            new SetCookbookShareRole(
                HttpContext.GetCaller(),
                cookbookId,
                shareId,
                request.Role.ToDomain()
            ),
            cancellationToken
        );
        return changed.IsSuccess ? NoContent() : ToRefusal(changed);
    }

    /// <summary>Stops a household reading the cookbook, or withdraws a link not yet used.</summary>
    /// <remarks>It takes effect at the household's next read.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="shareId">The share's id, from the list.</param>
    /// <response code="204">The share is gone.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the cookbook has no share with that id.</response>
    [HttpDelete("{shareId:guid}", Name = "EndCookbookShare")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> End(
        Guid householdId,
        Guid cookbookId,
        Guid shareId,
        CancellationToken cancellationToken
    )
    {
        var ended = await bus.InvokeAsync<Result>(
            new EndCookbookShare(HttpContext.GetCaller(), cookbookId, shareId),
            cancellationToken
        );
        return ended.IsSuccess ? NoContent() : ToRefusal(ended);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            NoSuchCookbook => StatusCode(
                Problems.NoSuchCookbook.Status,
                Problems.NoSuchCookbook.CreateProblemDetails(
                    "There is no cookbook with that id in this household."
                )
            ),
            NoSuchCookbookShare => StatusCode(
                Problems.NoSuchCookbookShare.Status,
                Problems.NoSuchCookbookShare.CreateProblemDetails(
                    "The cookbook has no household or link with that id."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
