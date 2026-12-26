using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Storage;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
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
public sealed class ImportsController(IMessageBus bus, DriveImportAvailability drive)
    : ControllerBase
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
            new StartImport(HttpContext.GetCaller(), request.Url, request.Text),
            cancellationToken
        );
        return started.IsSuccess
            ? AcceptedAtRoute(
                "GetImport",
                new { householdId, importId = started.Value.Id },
                started.Value.ToDetail()
            )
            : ToRefusal(started);
    }

    /// <summary>Starts an import of an uploaded PDF, Word file, photo or Paprika export. Its text is read in the background; a scan or a photo is read by an AI model, and a Paprika file by code alone.</summary>
    /// <remarks>
    /// Send one `multipart/form-data` part named `file`: a PDF, a Word `.docx` file, or a JPEG, PNG or HEIC photo, up to 10 MB, or a Paprika `.paprikarecipes` export, up to 50 MB. A Paprika file holds recipes whose fields are already separate: it is read with no model and its recipes are listed to choose from (a file with exactly one recipe goes straight to a draft). A file with no text (a scanned PDF, a photo, a Word file of pictures) is read by an AI model and the draft needs the member's confirmation. The kind is judged from the file's bytes, never from its name or declared type. The answer is the queued import; read it from the `Location` address until its state is no longer queued or fetched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="file">The file to import.</param>
    /// <response code="202">The import, queued. The text has not been read yet.</response>
    /// <response code="400">The file is missing, empty, not a PDF, a `.docx` file, a JPEG, PNG or HEIC photo, a Paprika export, or an old `.doc` file. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="409">The household is at its storage quota. Nothing was stored.</response>
    /// <response code="413">The file is larger than 10 MB, or 50 MB for a Paprika export.</response>
    [HttpPost("files", Name = "StartFileImport")]
    [Consumes("multipart/form-data")]
    [ImportFileSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportFileSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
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
                HttpContext.GetCaller(),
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
            : ToRefusal(started);
    }

    /// <summary>Starts an import of a file the member picked in Google Drive, read by the server as if it had been uploaded.</summary>
    /// <remarks>
    /// Send `fileId` and the `accessToken` Google gave the browser for the `drive.file` scope. The server reads the file from Drive (a Google Doc as a Word file; a Sheet, Slides file, folder or shortcut is refused), then goes on exactly as an upload does: same type detection by content, same limits, same chain. The token is used for this request only and never kept. The import records `driveFileId`. Read it from the `Location` address until its state is no longer queued or fetched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The file's Drive id and the access token.</param>
    /// <response code="202">The import, queued. The text has not been read yet.</response>
    /// <response code="400">Drive did not accept the token (`drive-access-expired`); or the file is a Google type that cannot be imported, empty, or not a supported kind (`import-file-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it; or Google Drive is not set up on this server; or the file is not the member's to open (`drive-file-unavailable`).</response>
    /// <response code="409">The household is at its storage quota. Nothing was stored.</response>
    /// <response code="413">The file is larger than 10 MB, or 50 MB for a Paprika export.</response>
    /// <response code="502">Google Drive did not answer.</response>
    [HttpPost("drive", Name = "StartDriveImport")]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    public async Task<ActionResult<ImportDetail>> StartDrive(
        Guid householdId,
        NewDriveImport request,
        CancellationToken cancellationToken
    )
    {
        if (drive.Picker is null)
            return StatusCode(
                Problems.DriveNotConfigured.Status,
                Problems.DriveNotConfigured.CreateProblemDetails(
                    "Google Drive is not set up on this server."
                )
            );

        var started = await bus.InvokeAsync<Result<Import>>(
            new StartDriveImport(
                HttpContext.GetCaller(),
                request.AccessToken ?? "",
                request.FileId ?? ""
            ),
            cancellationToken
        );
        return started.IsSuccess
            ? AcceptedAtRoute(
                "GetImport",
                new { householdId, importId = started.Value.Id },
                started.Value.ToDetail()
            )
            : ToRefusal(started);
    }

    /// <summary>Starts an import of the page a member's browser sent, with no fetch by the server.</summary>
    /// <remarks>
    /// Send one `multipart/form-data` request with the page's address as `url` and its HTML as the file part `page`, up to 5 MB, read as UTF-8. The address is kept without its `#` part. The import is recorded as a web address import whose snapshot is the page sent, and it is drafted in the background like any other; the server never fetches the page, so a site that refuses the server, or needs a sign-in, can be imported. The photo the draft names is still fetched by the server. Read the import from the `Location` address until its state is no longer queued or fetched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The page's address and its HTML.</param>
    /// <response code="202">The import, fetched. The draft has not been read yet.</response>
    /// <response code="400">The address is missing, too long, or not an absolute http or https address without a user name or password; or the page is missing or blank. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="413">The page is larger than 5 MB.</response>
    [HttpPost("pages", Name = "StartPageImport")]
    [Consumes("multipart/form-data")]
    [ImportPageSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportPageSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<ImportDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    public async Task<ActionResult<ImportDetail>> StartPage(
        Guid householdId,
        [FromForm] NewPageImport request,
        CancellationToken cancellationToken
    )
    {
        var started = await bus.InvokeAsync<Result<Import>>(
            new StartPageImport(
                HttpContext.GetCaller(),
                request.Url,
                await ReadAsync(request.Page, cancellationToken)
            ),
            cancellationToken
        );
        return started.IsSuccess
            ? AcceptedAtRoute(
                "GetImport",
                new { householdId, importId = started.Value.Id },
                started.Value.ToDetail()
            )
            : ToRefusal(started);
    }

    /// <summary>Reads an import: its state, why it failed, the facts of the page that was kept, and the draft read from it.</summary>
    /// <remarks>The draft is present once the state is drafted, and for pasted text so is the text itself. The page's bytes and where they are kept are never part of the answer. An import from a web address whose draft names an image also has an `image`: fetching, kept (read its preview from the image address) or failed; read the import again while it is fetching.</remarks>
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
            new GetImport(HttpContext.GetCaller(), importId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read);
    }

    /// <summary>Reads the preview of the photo copied from an imported web page.</summary>
    /// <remarks>
    /// Only the small preview (WebP, at most 640 px on its longest side) is served; the copied original never is. It is the household's own copy, never the page's address.
    /// The answer is private to the browser and may be cached for a year: send the image's `version` as `v`, which changes when the copy does.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The import's id.</param>
    /// <param name="v">The image's version token. It only varies the address.</param>
    /// <response code="200">The preview.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such import in it, or the import holds no kept photo.</response>
    [HttpGet("{importId:guid}/image", Name = "GetImportImage")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> GetImage(
        Guid householdId,
        Guid importId,
        [FromQuery] string? v,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Blob>>(
            new GetImportImage(HttpContext.GetCaller(), importId),
            cancellationToken
        );
        return read.IsSuccess ? ServeUnchangingPicture(read.Value) : ToRefusal(read);
    }

    /// <summary>Reads one of the pictures a drafted import was read from, to check the draft against.</summary>
    /// <remarks>
    /// A photo has one picture; a Word file of pictures has each that the model was sent, in the same order; a scanned PDF and every other import have none. The import's `sourcePictures` says how many.
    /// The answer is the copy the model was sent: upright, sRGB, no metadata, at most 2,000 px on its longest side. The original is never served.
    /// It is private to the browser and may be cached for a year: an import's file never changes.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The import's id.</param>
    /// <param name="index">The picture's place, from 0.</param>
    /// <response code="200">The picture.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such import in it, or the import has no such picture to show.</response>
    [HttpGet("{importId:guid}/source-pictures/{index:int}", Name = "GetImportSourcePicture")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/jpeg")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> GetSourcePicture(
        Guid householdId,
        Guid importId,
        int index,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Blob>>(
            new GetImportSourcePicture(HttpContext.GetCaller(), importId, index),
            cancellationToken
        );
        return read.IsSuccess ? ServeUnchangingPicture(read.Value) : ToRefusal(read);
    }

    /// <summary>Lists the household's imports that are not finished: being read, waiting for a choice, drafted and waiting for review, or failed.</summary>
    /// <remarks>Newest first, at most 50. Imports that were saved, discarded or whose recipe was deleted are not listed. A recipe chosen from a document names that document's import in `parentId`.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The unfinished imports.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "ListImports")]
    [ProducesResponseType<IReadOnlyList<ImportListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<ImportListItem>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<IReadOnlyList<Import>>(
                    new ListImports(HttpContext.GetCaller()),
                    cancellationToken
                )
            )
                .Select(import => import.ToListItem())
                .ToList()
        );

    /// <summary>Starts an import of each chosen recipe of a document that holds several.</summary>
    /// <remarks>Each chosen recipe becomes an import of its own, kept with its own part of the text, and is read in the background. The answer lists them in the order asked. A recipe chosen before is answered with the import already made for it, and no second one is made. The document's import stays waiting, so more can be chosen later.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The id of the import that is waiting for a choice.</param>
    /// <param name="request">The places of the recipes to import.</param>
    /// <response code="202">The imports of the chosen recipes, queued to be read.</response>
    /// <response code="400">No place was given, one was given twice, or one is not among the recipes found. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such import in it.</response>
    /// <response code="409">The import is not waiting for a choice.</response>
    [HttpPost("{importId:guid}/choices", Name = "ChooseImportRecipes")]
    [ProducesResponseType<IReadOnlyList<ImportDetail>>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<ImportDetail>>> Choose(
        Guid householdId,
        Guid importId,
        NewImportChoice request,
        CancellationToken cancellationToken
    )
    {
        var chosen = await bus.InvokeAsync<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(
                HttpContext.GetCaller(),
                importId,
                request.Indexes ?? [],
                request.Whole
            ),
            cancellationToken
        );
        return chosen.IsSuccess
            ? Accepted(chosen.Value.Select(import => import.ToDetail()).ToList())
            : ToRefusal(chosen);
    }

    /// <summary>Has a model read a drafted import's page or text again.</summary>
    /// <remarks>
    /// For a draft the page's own data gave badly. The model copies the ingredients and the steps, with their headings, from the kept page or text, and they replace the draft's; a part it does not give keeps what it was, and so do the title, the times and the photo.
    /// The replaced parts are marked in `aiFilled`. A refusal leaves the draft as it was. Read the import again for the new draft.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The import's id.</param>
    /// <response code="204">The draft was replaced.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such import in it.</response>
    /// <response code="409">The import has no draft, a recipe was already saved from it, or it has no text to read: a scan, a photo or a Paprika recipe.</response>
    /// <response code="429">The household has spent its model budget for the month (`model-budget-spent`), or every household together has reached the server's model ceiling (`model-ceiling-reached`); the model was not asked.</response>
    /// <response code="502">The model did not answer in the form asked for, or nothing it answered is in the text (`model-answer-not-usable`).</response>
    /// <response code="503">No model is available (`model-unavailable`), or the household's own AI key cannot be used (`household-model-key-not-usable`).</response>
    [HttpPost("{importId:guid}/ai-reading", Name = "ReadImportWithAi")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        Problems.ContentType
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status503ServiceUnavailable,
        Problems.ContentType
    )]
    public async Task<ActionResult> ReadWithAi(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result>(
            new ReadImportWithAi(HttpContext.GetCaller(), importId),
            cancellationToken
        );
        return read.IsSuccess ? NoContent() : ToRefusal(read);
    }

    /// <summary>Discards an import that is waiting for a choice, waiting for review or failed.</summary>
    /// <remarks>Its stored file or text, and the copy of the page's photo if it holds one, are removed and it leaves the queue; the record stays. Recipes already chosen from a discarded document are not touched. If the stored copy cannot be removed at that moment the import is still discarded and the failure is logged.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="importId">The import's id.</param>
    /// <response code="204">The import was discarded.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such import in it.</response>
    /// <response code="409">A recipe was already saved from the import, or the import is being read, was already discarded or had its recipe deleted.</response>
    [HttpDelete("{importId:guid}", Name = "DiscardImport")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> Discard(
        Guid householdId,
        Guid importId,
        CancellationToken cancellationToken
    )
    {
        var discarded = await bus.InvokeAsync<Result>(
            new DiscardImport(HttpContext.GetCaller(), importId),
            cancellationToken
        );
        return discarded.IsSuccess ? NoContent() : ToRefusal(discarded);
    }

    /// <summary>Answers with a picture whose address always gives the same bytes: private, cached for a year, never sniffed.</summary>
    private FileContentResult ServeUnchangingPicture(Blob picture)
    {
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(picture.Content, picture.ContentType);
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

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            StorageQuotaReached reached => StatusCode(
                Problems.StorageQuotaReached.Status,
                StorageRefusals.ToProblem(reached)
            ),
            ImportUrlInvalid => StatusCode(
                Problems.ImportUrlInvalid.Status,
                Problems.ImportUrlInvalid.CreateProblemDetails(
                    "Give the full address of a web page, starting with http:// or https://, with no user name or password."
                )
            ),
            ImportTextInvalid => StatusCode(
                Problems.ImportTextInvalid.Status,
                Problems.ImportTextInvalid.CreateProblemDetails(
                    "Paste the recipe's text: it cannot be blank or longer than 100,000 characters."
                )
            ),
            ImportSourceAmbiguous => StatusCode(
                Problems.ImportSourceAmbiguous.Status,
                Problems.ImportSourceAmbiguous.CreateProblemDetails(
                    "Give a web address or pasted text to import, not both."
                )
            ),
            ImportFileInvalid invalid => StatusCode(
                Problems.ImportFileInvalid.Status,
                Problems.ImportFileInvalid.CreateProblemDetails(
                    invalid.Reason switch
                    {
                        ImportFileReason.Empty =>
                            "The file is empty. Choose a PDF, a Word .docx file, a photo or a Paprika export with a recipe in it.",
                        ImportFileReason.LegacyWord =>
                            "That is an old Word .doc file, or a Word file protected by a password. Remove the password, or open it in Word and save it as .docx or as a PDF, then choose that.",
                        _ =>
                            "Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file.",
                    }
                )
            ),
            ImportFileTooLarge => StatusCode(
                Problems.ImportFileTooLarge.Status,
                Problems.ImportFileTooLarge.CreateProblemDetails(
                    ImportFileSizeLimitAttribute.TooLargeDetail
                )
            ),
            DriveFileUnavailable => StatusCode(
                Problems.DriveFileUnavailable.Status,
                Problems.DriveFileUnavailable.CreateProblemDetails(
                    "This file is not in your Google Drive, or Kung Food was not allowed to open it. Pick it again."
                )
            ),
            DriveAccessExpired => StatusCode(
                Problems.DriveAccessExpired.Status,
                Problems.DriveAccessExpired.CreateProblemDetails(
                    "Google Drive did not accept the permission. Choose the files again."
                )
            ),
            DriveUnavailable => StatusCode(
                Problems.DriveUnavailable.Status,
                Problems.DriveUnavailable.CreateProblemDetails(
                    "Google Drive did not answer. Try again in a moment."
                )
            ),
            ImportPageInvalid => StatusCode(
                Problems.ImportPageInvalid.Status,
                Problems.ImportPageInvalid.CreateProblemDetails(
                    "The page is empty. Open the recipe's page and try again."
                )
            ),
            ImportPageTooLarge => StatusCode(
                Problems.ImportPageTooLarge.Status,
                Problems.ImportPageTooLarge.CreateProblemDetails(
                    ImportPageSizeLimitAttribute.TooLargeDetail
                )
            ),
            ImportChoiceInvalid => StatusCode(
                Problems.ImportChoiceInvalid.Status,
                Problems.ImportChoiceInvalid.CreateProblemDetails(
                    "Choose at least one of the recipes found, each at most once."
                )
            ),
            ImportHasNoChoice => StatusCode(
                Problems.ImportHasNoChoice.Status,
                Problems.ImportHasNoChoice.CreateProblemDetails(
                    "This import is not waiting for a choice of recipes."
                )
            ),
            ImportAlreadySaved => StatusCode(
                Problems.ImportAlreadySaved.Status,
                Problems.ImportAlreadySaved.CreateProblemDetails(
                    "A recipe was already saved from this import. Change or delete the recipe instead."
                )
            ),
            ImportHasNoDraft => StatusCode(
                Problems.ImportHasNoDraft.Status,
                Problems.ImportHasNoDraft.CreateProblemDetails(
                    "This import has no draft to read again."
                )
            ),
            ImportHasNoText => StatusCode(
                Problems.ImportHasNoText.Status,
                Problems.ImportHasNoText.CreateProblemDetails(
                    "This import has no text for AI to read."
                )
            ),
            ImportNotDiscardable => StatusCode(
                Problems.ImportNotDiscardable.Status,
                Problems.ImportNotDiscardable.CreateProblemDetails(
                    "Only an import that is waiting for a choice, waiting for review or failed can be discarded."
                )
            ),
            NoSuchImportImage => StatusCode(
                Problems.NoSuchImportImage.Status,
                Problems.NoSuchImportImage.CreateProblemDetails("The import holds no copied photo.")
            ),
            NoSuchImportSourcePicture => StatusCode(
                Problems.NoSuchImportSourcePicture.Status,
                Problems.NoSuchImportSourcePicture.CreateProblemDetails(
                    "The import has no such picture to show."
                )
            ),
            NoSuchImport => StatusCode(
                Problems.NoSuchImport.Status,
                Problems.NoSuchImport.CreateProblemDetails(
                    "There is no import with that id in this household."
                )
            ),
            var error => ModelRefusals.ToProblem(error) is { Status: { } status } model
                ? StatusCode(status, model)
                : StatusCode(StatusCodes.Status500InternalServerError),
        };
}
