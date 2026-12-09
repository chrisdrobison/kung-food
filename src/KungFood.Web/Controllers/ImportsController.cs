using FluentResults;
using KungFood.Application.Imports;
using KungFood.Contracts;
using KungFood.Domain.Imports;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's imports of web pages and pasted text.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/imports")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class ImportsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Starts an import of a web page or of pasted text. Either is read in the background.</summary>
    /// <remarks>
    /// Give exactly one of `url` and `text`. The answer is the queued import (a web page, still to be fetched) or the fetched one (pasted text, kept at once). Read it from the `Location` address until its state is no longer queued or fetched to see what came of it.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The page's address, or the recipe's text.</param>
    /// <response code="202">The import, queued or fetched. The draft has not been read yet.</response>
    /// <response code="400">The address is missing, too long, or not an absolute http or https address without a user name or password; or the text is blank or over 100,000 characters; or both were given. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPost(Name = "StartImport")]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ImportDetail>> Start(
        Guid householdId,
        NewImport request,
        CancellationToken cancellationToken
    )
    {
        var started = await bus.InvokeAsync<Result<Import>>(
            new StartImport(HttpContext.Caller(), request.Url, request.Text),
            cancellationToken
        );
        return started.IsSuccess
            ? AcceptedAtRoute(
                "GetImport",
                new { householdId, importId = started.Value.Id },
                started.Value.ToDetail()
            )
            : Refused(started);
    }

    /// <summary>Reads an import: its state, why it failed, the facts of the page that was kept, and the draft read from it.</summary>
    /// <remarks>The draft is present once the state is drafted, and for pasted text so is the text itself. The page's bytes and where they are kept are never part of the answer.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The import's id.</param>
    /// <response code="200">The import.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such import in it.</response>
    [HttpGet("{importId:guid}", Name = "GetImport")]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ImportDetail>> Get(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Import>>(
            new GetImport(HttpContext.Caller(), importId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : Refused(read);
    }

    /// <summary>Undoes a saved import: removes the recipe it made and the copy of the page it kept.</summary>
    /// <remarks>
    /// The import stays as a record in the state undone, with no page, draft or recipe. A recipe that was edited after the import is removed
    /// only when the request confirms losing the edits; without it the answer is a 409 that says how many edits there were.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The import's id.</param>
    /// <param name="request">Whether the member confirmed losing edits made since the import.</param>
    /// <response code="200">The import, now undone.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such import in it.</response>
    /// <response code="409">The import is not saved (it is not finished, failed, or was already undone), or the recipe was edited after the import and the undo was not confirmed. The problem's `edits` member counts the edits in the second case.</response>
    [HttpPost("{importId:guid}/undo", Name = "UndoImport")]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<ImportDetail>> Undo(
        Guid householdId,
        Guid importId,
        ImportUndo request,
        CancellationToken cancellationToken
    )
    {
        var undone = await bus.InvokeAsync<Result<Import>>(
            new UndoImport(HttpContext.Caller(), importId, request.ConfirmLosingEdits),
            cancellationToken
        );
        return undone.IsSuccess ? Ok(undone.Value.ToDetail()) : Refused(undone);
    }

    private ObjectResult EditedRefusal(ImportHasEdits edited)
    {
        var problem = Problems.ImportHasEdits.Refusing(
            "The recipe was edited after the import. Undoing it loses those edits; ask again with the loss confirmed."
        );
        problem.Extensions["edits"] = edited.Edits;
        return StatusCode(Problems.ImportHasEdits.Status, problem);
    }

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            ImportUrlInvalid => StatusCode(
                Problems.ImportUrlInvalid.Status,
                Problems.ImportUrlInvalid.Refusing(
                    "Give the full address of a web page, starting with http:// or https://, with no user name or password."
                )
            ),
            ImportTextInvalid => StatusCode(
                Problems.ImportTextInvalid.Status,
                Problems.ImportTextInvalid.Refusing(
                    "Paste the recipe's text: it cannot be blank or longer than 100,000 characters."
                )
            ),
            ImportSourceAmbiguous => StatusCode(
                Problems.ImportSourceAmbiguous.Status,
                Problems.ImportSourceAmbiguous.Refusing(
                    "Give a web address or pasted text to import, not both."
                )
            ),
            NoSuchImport => StatusCode(
                Problems.NoSuchImport.Status,
                Problems.NoSuchImport.Refusing("There is no import with that id in this household.")
            ),
            ImportNotSaved => StatusCode(
                Problems.ImportNotSaved.Status,
                Problems.ImportNotSaved.Refusing(
                    "The import has no saved recipe to undo. It is not finished, it failed, or it was already undone."
                )
            ),
            ImportHasEdits edited => EditedRefusal(edited),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
