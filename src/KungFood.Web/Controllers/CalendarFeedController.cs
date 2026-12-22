using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Contracts;
using KungFood.Domain.Calendar;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's calendar feed: turning it on and off, and making a new address for it.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/calendar-feed")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class CalendarFeedController(IMessageBus bus) : ControllerBase
{
    /// <summary>Says whether the household's calendar feed is on.</summary>
    /// <remarks>The address is never given again after it was made; to get a new one, replace it.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">Whether the feed is on, and when it was turned on.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpGet(Name = "GetCalendarFeedStatus")]
    [ProducesResponseType<CalendarFeedStatus>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CalendarFeedStatus>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<Result<CalendarFeed?>>(
                    new GetCalendarFeedStatus(HttpContext.GetCaller()),
                    cancellationToken
                )
            ).Value.ToStatus()
        );

    /// <summary>Turns the household's calendar feed on.</summary>
    /// <remarks>Any member may. The secret in the address is shown only here and in the answer to a replacement.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="201">The address of the feed. Anyone who has it can read the household's planned meals.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="409">The feed is already on (`calendar-feed-already-on`).</response>
    [HttpPost(Name = "TurnOnCalendarFeed")]
    [ProducesResponseType<CalendarFeedAddress>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CalendarFeedAddress>> TurnOn(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var turnedOn = await bus.InvokeAsync<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(HttpContext.GetCaller()),
            cancellationToken
        );
        return turnedOn.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, turnedOn.Value.ToAddress())
            : ToRefusal(turnedOn);
    }

    /// <summary>Makes a new address for the feed; the old one stops working at once.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The new address. It is shown only here.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    /// <response code="409">The feed is off (`calendar-feed-off`), so it has no address to replace.</response>
    [HttpPost("replacement", Name = "ReplaceCalendarFeed")]
    [ProducesResponseType<CalendarFeedAddress>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<CalendarFeedAddress>> Replace(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var replaced = await bus.InvokeAsync<Result<IssuedCalendarFeed>>(
            new ReplaceCalendarFeed(HttpContext.GetCaller()),
            cancellationToken
        );
        return replaced.IsSuccess ? Ok(replaced.Value.ToAddress()) : ToRefusal(replaced);
    }

    /// <summary>Turns the feed off; its address stops working and is forgotten.</summary>
    /// <remarks>Turning off a feed that is off is not an error.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="204">The feed is off.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpDelete(Name = "TurnOffCalendarFeed")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> TurnOff(Guid householdId, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync<Result>(
            new TurnOffCalendarFeed(HttpContext.GetCaller()),
            cancellationToken
        );
        return NoContent();
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            CalendarFeedAlreadyOn => StatusCode(
                Problems.CalendarFeedAlreadyOn.Status,
                Problems.CalendarFeedAlreadyOn.CreateProblemDetails(
                    "The calendar feed is already on. Make a new address to get one."
                )
            ),
            CalendarFeedOff => StatusCode(
                Problems.CalendarFeedOff.Status,
                Problems.CalendarFeedOff.CreateProblemDetails(
                    "The calendar feed is off, so it has no address to replace. Turn it on."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
