using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.PublicCookbooks;
using KungFood.Contracts;
using KungFood.Domain.PublicCookbooks;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The household's side of a cookbook's public page: turning it on and off and reading its link.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/cookbooks/{cookbookId:guid}/public-link")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class PublicCookbookLinksController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the public link of a cookbook of the household.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The link's path and when it was made; both are null when the public page is off.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpGet(Name = "GetPublicCookbookLink")]
    [ProducesResponseType<PublicCookbookLinkStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PublicCookbookLinkStatus>> Get(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<PublicCookbookLink?>>(
            new GetPublicCookbookLink(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToStatus()) : ToRefusal(read);
    }

    /// <summary>Turns the cookbook's public page on.</summary>
    /// <remarks>Any member may. A page that is on answers the link it has, so two members turning it on at once get the same one. Anyone who has the link can read the cookbook and its recipes with no account. The link does not expire; turning the page off ends it, and turning it on again makes a new one.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The link's path and when it was made.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it. A cookbook of another household is the same response, also when it is shared with this one.</response>
    [HttpPut(Name = "TurnOnPublicCookbookLink")]
    [ProducesResponseType<PublicCookbookLinkStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<PublicCookbookLinkStatus>> TurnOn(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var turnedOn = await bus.InvokeAsync<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return turnedOn.IsSuccess ? Ok(turnedOn.Value.ToStatus()) : ToRefusal(turnedOn);
    }

    /// <summary>Turns the cookbook's public page off.</summary>
    /// <remarks>The page, its recipes and its photos are not found at once. A page that is off stays off.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="204">The public page is off.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it.</response>
    [HttpDelete(Name = "TurnOffPublicCookbookLink")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> TurnOff(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var turnedOff = await bus.InvokeAsync<Result>(
            new TurnOffPublicCookbookLink(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return turnedOff.IsSuccess ? NoContent() : ToRefusal(turnedOff);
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
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
