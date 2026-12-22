using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Storage;
using KungFood.Contracts;
using KungFood.Domain.Archives;
using KungFood.Web.Archives;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Bringing the zip that Download everything made back into a household.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/archive-restores")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class ArchiveRestoresController(IMessageBus bus) : ControllerBase
{
    /// <summary>Starts bringing an uploaded archive into the household. Its recipes, photos and cookbooks are added in the background.</summary>
    /// <remarks>
    /// Send one `multipart/form-data` part named `file`: the zip that `GET .../export` made, up to 100 MB. The zip is checked before anything is kept: it must be a Kung Food archive (a `manifest.json` of format version 1) and stay within the size and entry limits. Every recipe becomes a new recipe with new ids, a restored recipe starts at version 1 and kept versions are not restored. A recipe the household already has with the same title and content is skipped, so bringing the same archive in twice adds nothing. The answer is the queued restore; read it from the `Location` address until its state is done or failed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="file">The archive to bring in.</param>
    /// <response code="202">The restore, queued.</response>
    /// <response code="400">The file is missing, empty, not a zip, not a Kung Food archive, or it breaks a guard. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="409">The household is at its storage quota, or the archive is larger than what is left of it. Nothing was stored.</response>
    /// <response code="413">The file is larger than 100 MB.</response>
    [HttpPost(Name = "StartArchiveRestore")]
    [Consumes("multipart/form-data")]
    [ArchiveSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = ArchiveSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<ArchiveRestoreDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    public async Task<ActionResult<ArchiveRestoreDetail>> Start(
        Guid householdId,
        IFormFile? file,
        CancellationToken cancellationToken
    )
    {
        if (file is { Length: > ArchiveRules.UploadMaxBytes })
            return ToRefusal(Result.Fail(new ArchiveRefused(ArchiveProblem.TooLarge)));

        var started = await bus.InvokeAsync<Result<ArchiveRestore>>(
            new StartArchiveRestore(
                HttpContext.GetCaller(),
                file?.FileName,
                await ReadAsync(file, cancellationToken)
            ),
            cancellationToken
        );
        return started.IsSuccess
            ? AcceptedAtRoute(
                "GetArchiveRestore",
                new { householdId, restoreId = started.Value.Id },
                started.Value.ToDetail()
            )
            : ToRefusal(started);
    }

    /// <summary>Reads an archive being brought in: its state, progress and, once done, what was added.</summary>
    /// <remarks>The summary counts the recipes added and the ones already here, the photos added, the cookbooks made and the ones given recipes they lacked, and names each file that could not be read with why.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="restoreId">The restore's id.</param>
    /// <response code="200">The restore.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such archive in it.</response>
    [HttpGet("{restoreId:guid}", Name = "GetArchiveRestore")]
    [ProducesResponseType<ArchiveRestoreDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ArchiveRestoreDetail>> Get(
        Guid householdId,
        Guid restoreId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<ArchiveRestore>>(
            new GetArchiveRestore(HttpContext.GetCaller(), restoreId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read);
    }

    /// <summary>Lists the archives most recently brought into the household, so a member who left the page can find the result.</summary>
    /// <remarks>Newest first, at most 10.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The restores.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "ListArchiveRestores")]
    [ProducesResponseType<IReadOnlyList<ArchiveRestoreDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<ArchiveRestoreDetail>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<IReadOnlyList<ArchiveRestore>>(
                    new ListArchiveRestores(HttpContext.GetCaller()),
                    cancellationToken
                )
            )
                .Select(restore => restore.ToDetail())
                .ToList()
        );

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
            ArchiveRefused { Problem: ArchiveProblem.TooLarge } => StatusCode(
                Problems.ArchiveTooLarge.Status,
                Problems.ArchiveTooLarge.CreateProblemDetails(
                    ArchiveSentences.DescribeProblem(ArchiveProblem.TooLarge)
                )
            ),
            ArchiveRefused refused => StatusCode(
                Problems.ArchiveInvalid.Status,
                Problems.ArchiveInvalid.CreateProblemDetails(
                    ArchiveSentences.DescribeProblem(refused.Problem)
                )
            ),
            StorageQuotaReached reached => StatusCode(
                Problems.StorageQuotaReached.Status,
                StorageRefusals.ToProblem(reached)
            ),
            NoSuchArchiveRestore => StatusCode(
                Problems.NoSuchArchiveRestore.Status,
                Problems.NoSuchArchiveRestore.CreateProblemDetails(
                    "There is no archive with that id in this household."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
