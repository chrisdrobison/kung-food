using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.CookLog;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A recipe's cook log: the times it was cooked, with a verdict per eater.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/recipes/{recipeId:guid}/cook-log")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class CookLogController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the times a recipe was cooked, newest first.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The entries by date cooked, newest first, then by when they were recorded, each with its verdicts by eater name.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet(Name = "ListCookLog")]
    [ProducesResponseType<IReadOnlyList<CookLogEntryDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<CookLogEntryDetail>>> List(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<CookLogEntry>>>(
            new ListCookLog(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<CookLogEntryDetail>)[.. listed.Value.Select(e => e.ToDetail())])
            : Refused(listed);
    }

    /// <summary>Records that the recipe was cooked.</summary>
    /// <remarks>
    /// The date is the member's own calendar date; the server applies no time zone to it and refuses one more than a day after its own UTC date.
    /// An eater in `verdicts` must belong to the household; the eater's name is kept with the verdict.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The date cooked, scale, note and verdicts.</param>
    /// <response code="201">The new entry.</response>
    /// <response code="400">The date is missing, in the future or before 1900 (`cook-log-date-invalid`), the scale is not above 0 (`cook-log-scale-invalid`), a note is too long (`cook-log-note-too-long`), or a verdict names an eater who is not in the household or names one twice (`cook-log-verdict-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpPost(Name = "RecordCookLogEntry")]
    [ProducesResponseType<CookLogEntryDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CookLogEntryDetail>> Record(
        Guid householdId,
        Guid recipeId,
        NewCookLogEntry request,
        CancellationToken cancellationToken
    )
    {
        var recorded = await bus.InvokeAsync<Result<CookLogEntry>>(
            new RecordCookLogEntry(HttpContext.Caller(), recipeId, request.ToDraft()),
            cancellationToken
        );
        return recorded.IsSuccess
            ? CreatedAtRoute(
                "ListCookLog",
                new { householdId, recipeId },
                recorded.Value.ToDetail()
            )
            : Refused(recorded);
    }

    /// <summary>Changes a cook log entry.</summary>
    /// <remarks>The date, scale, note and verdicts are replaced. A verdict of an eater no longer in the household may be sent again to keep it.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="entryId">The entry's id.</param>
    /// <param name="request">What the entry becomes.</param>
    /// <response code="200">The entry as changed.</response>
    /// <response code="400">As when recording: a date, scale, note or verdict is not valid. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or no such entry on the recipe.</response>
    [HttpPut("{entryId:guid}", Name = "ChangeCookLogEntry")]
    [ProducesResponseType<CookLogEntryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CookLogEntryDetail>> Change(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CookLogEntryChanges request,
        CancellationToken cancellationToken
    )
    {
        var changed = await bus.InvokeAsync<Result<CookLogEntry>>(
            new ChangeCookLogEntry(HttpContext.Caller(), recipeId, entryId, request.ToDraft()),
            cancellationToken
        );
        return changed.IsSuccess ? Ok(changed.Value.ToDetail()) : Refused(changed);
    }

    /// <summary>Deletes a cook log entry with its verdicts.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="entryId">The entry's id.</param>
    /// <response code="204">The entry is gone.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or no such entry on the recipe.</response>
    [HttpDelete("{entryId:guid}", Name = "DeleteCookLogEntry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken
    )
    {
        var deleted = await bus.InvokeAsync<Result>(
            new DeleteCookLogEntry(HttpContext.Caller(), recipeId, entryId),
            cancellationToken
        );
        return deleted.IsSuccess ? NoContent() : Refused(deleted);
    }

    private ActionResult Refused(ResultBase result)
    {
        switch (result.Errors[0])
        {
            case CookLogDateInvalid refusal:
                var date = Problems.CookLogDateInvalid.Refusing(
                    refusal.Problem switch
                    {
                        CookLogDateProblem.Missing => "Say the date it was cooked.",
                        CookLogDateProblem.Future =>
                            "A recipe cannot have been cooked in the future.",
                        _ => "The date cooked cannot be before 1900.",
                    }
                );
                date.Extensions["reason"] = refusal.Problem switch
                {
                    CookLogDateProblem.Missing => "missing",
                    CookLogDateProblem.Future => "future",
                    _ => "too-old",
                };
                return StatusCode(Problems.CookLogDateInvalid.Status, date);
            case CookLogScaleInvalid refusal:
                return StatusCode(
                    Problems.CookLogScaleInvalid.Status,
                    Problems.CookLogScaleInvalid.Refusing(
                        $"The scale must be above 0, with a numerator and a denominator of at most {refusal.Limit}."
                    )
                );
            case CookLogNoteTooLong refusal:
                return StatusCode(
                    Problems.CookLogNoteTooLong.Status,
                    Problems.CookLogNoteTooLong.Refusing(
                        $"A note is at most {refusal.Limit} characters."
                    )
                );
            case CookLogVerdictInvalid refusal:
                var verdict = Problems.CookLogVerdictInvalid.Refusing(
                    refusal.Problem == CookLogVerdictProblem.UnknownEater
                        ? "A verdict names someone who does not eat in this household."
                        : "An eater can have only one verdict on an entry."
                );
                verdict.Extensions["reason"] =
                    refusal.Problem == CookLogVerdictProblem.UnknownEater
                        ? "unknown-eater"
                        : "repeated-eater";
                return StatusCode(Problems.CookLogVerdictInvalid.Status, verdict);
            case NoSuchCookLogEntry:
                return StatusCode(
                    Problems.NoSuchCookLogEntry.Status,
                    Problems.NoSuchCookLogEntry.Refusing(
                        "There is no cook log entry with that id on this recipe."
                    )
                );
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.Refusing(
                        "There is no recipe with that id in this household."
                    )
                );
            default:
                return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
