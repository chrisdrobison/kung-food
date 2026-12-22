using System.Text;
using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Domain.Calendar;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The calendar feed itself, read by a calendar app that is not signed in: the secret in the address is the only credential.</summary>
[ApiController]
[Route("/api/calendar")]
public sealed class PublicCalendarFeedController(IMessageBus bus) : ControllerBase
{
    private const string NoReferrer = "no-referrer";

    /// <summary>Reads a household's planned meals as an iCalendar feed.</summary>
    /// <remarks>
    /// Holds the meals from four weeks before the current week to twelve weeks after it, as all-day events; weeks start on Monday and
    /// the current week is the one of today's date in UTC. A meal marked not cooked is left out.
    /// </remarks>
    /// <param name="secret">The secret of the address, as given when the feed was turned on or replaced.</param>
    /// <response code="200">The feed, as <c>text/calendar; charset=utf-8</c>.</response>
    /// <response code="404">No feed has that address: it is unknown, was replaced or the feed was turned off. All of these give this one response.</response>
    [AllowAnonymous]
    [HttpGet("{secret}.ics", Name = "ReadCalendarFeed")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/calendar")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<string>> Read(string secret, CancellationToken cancellationToken)
    {
        Response.Headers["Referrer-Policy"] = NoReferrer;
        var read = await bus.InvokeAsync<Result<string>>(
            new ReadCalendarFeed(secret),
            cancellationToken
        );
        if (read.IsFailed)
        {
            Response.Headers.CacheControl = "no-store";
            var problem = Problems.NoSuchCalendarFeed.CreateProblemDetails(
                "No calendar feed has that address. It may have been replaced or turned off."
            );
            problem.Instance = "/api/calendar";
            return StatusCode(Problems.NoSuchCalendarFeed.Status, problem);
        }

        Response.Headers.CacheControl = "private, max-age=900";
        return File(Encoding.UTF8.GetBytes(read.Value), CalendarFeedRules.ContentType);
    }
}
