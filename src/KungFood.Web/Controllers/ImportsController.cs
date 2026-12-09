using FluentResults;
using KungFood.Application.Imports;
using KungFood.Contracts;
using KungFood.Domain.Imports;
using KungFood.Web.Auth;
using KungFood.Web.Imports;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's imports of web pages, pasted text and uploaded files.</summary>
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

    /// <summary>Starts an import of an uploaded PDF, Word file or photo. Its text is read in the background; a scan or a photo is read by an AI model.</summary>
    /// <remarks>
    /// Send one `multipart/form-data` part named `file`: a PDF, a Word `.docx` file, or a JPEG, PNG or HEIC photo, up to 10 MB. A file with no text (a scanned PDF, a photo, a Word file of pictures) is read by an AI model and the draft needs the member's confirmation. The kind is judged from the file's bytes, never from its name or declared type. The answer is the queued import; read it from the `Location` address until its state is no longer queued or fetched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="file">The file to import.</param>
    /// <response code="202">The import, queued. The text has not been read yet.</response>
    /// <response code="400">The file is missing, empty, not a PDF, a `.docx` file, a JPEG, PNG or HEIC photo, or an old `.doc` file. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="413">The file is larger than 10 MB.</response>
    [HttpPost("files", Name = "StartFileImport")]
    [Consumes("multipart/form-data")]
    [ImportFileSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportFileSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    public async Task<ActionResult<ImportDetail>> StartFile(
        Guid householdId,
        IFormFile? file,
        CancellationToken cancellationToken
    )
    {
        var started = await bus.InvokeAsync<Result<Import>>(
            new StartFileImport(
                HttpContext.Caller(),
                file?.FileName,
                await ReadAsync(file, cancellationToken)
            ),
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

    private static async Task<byte[]> ReadAsync(
        IFormFile? file,
        CancellationToken cancellationToken
    )
    {
        if (file is null || file.Length == 0)
            return [];

        await using var stream = file.OpenReadStream();
        var content = new byte[file.Length];
        await stream.ReadExactlyAsync(content, cancellationToken);
        return content;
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
            ImportFileInvalid invalid => StatusCode(
                Problems.ImportFileInvalid.Status,
                Problems.ImportFileInvalid.Refusing(
                    invalid.Reason switch
                    {
                        ImportFileReason.Empty =>
                            "The file is empty. Choose a PDF, a Word .docx file or a photo with a recipe in it.",
                        ImportFileReason.LegacyWord =>
                            "That is an old Word .doc file, or a Word file protected by a password. Remove the password, or open it in Word and save it as .docx or as a PDF, then choose that.",
                        _ => "Choose a PDF, a Word .docx file or a photo.",
                    }
                )
            ),
            ImportFileTooLarge => StatusCode(
                Problems.ImportFileTooLarge.Status,
                Problems.ImportFileTooLarge.Refusing(ImportFileSizeLimitAttribute.TooLargeDetail)
            ),
            NoSuchImport => StatusCode(
                Problems.NoSuchImport.Status,
                Problems.NoSuchImport.Refusing("There is no import with that id in this household.")
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
