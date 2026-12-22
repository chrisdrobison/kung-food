using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.RecipePhotos;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using KungFood.Web.RecipePhotos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A recipe's photo: add or replace it, remove it, and read its sized copies.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/recipes/{recipeId:guid}/photo")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class RecipePhotosController(IMessageBus bus) : ControllerBase
{
    /// <summary>Makes a file the recipe's photo, replacing the one it has.</summary>
    /// <remarks>
    /// Send one `multipart/form-data` part named `file`: a JPEG, PNG, WebP or HEIC photo up to 15 MB, judged from its bytes and not its name or declared type.
    /// The original is kept; the sized copies and a placeholder are made in the background. The answer shows the photo as processing: read the recipe until its photo is ready or failed.
    /// The photo is not part of the recipe's versions, so replacing it makes no version and restoring a version leaves it.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="file">The photo.</param>
    /// <response code="202">The photo, processing. The recipe's previous photo, if any, is already replaced.</response>
    /// <response code="400">The file is missing, empty, not a photo, or a picture format that is not accepted. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    /// <response code="409">The household is at its storage quota. Nothing was stored.</response>
    /// <response code="413">The file is larger than 15 MB, or has more pixels than may be decoded.</response>
    [HttpPut(Name = "PutRecipePhoto")]
    [Consumes("multipart/form-data")]
    [RecipePhotoSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = RecipePhotoSizeLimitAttribute.BodyLimit)]
    [ProducesResponseType<RecipePhotoDetail>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(
        StatusCodes.Status413PayloadTooLarge,
        Problems.ContentType
    )]
    public async Task<ActionResult<RecipePhotoDetail>> SetPhoto(
        Guid householdId,
        Guid recipeId,
        IFormFile? file,
        CancellationToken cancellationToken
    )
    {
        var added = await bus.InvokeAsync<Result<RecipePhoto>>(
            new AddRecipePhoto(
                HttpContext.GetCaller(),
                recipeId,
                await ReadAsync(file, cancellationToken)
            ),
            cancellationToken
        );
        return added.IsSuccess
            ? AcceptedAtRoute("GetRecipe", new { householdId, recipeId }, added.Value.ToDetail())
            : ToRefusal(added);
    }

    /// <summary>Removes the recipe's photo, its original and every sized copy.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The photo is removed.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, or the recipe has no photo.</response>
    [HttpDelete(Name = "DeleteRecipePhoto")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemoveRecipePhoto(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : ToRefusal(removed);
    }

    /// <summary>Reads one sized copy of the recipe's photo.</summary>
    /// <remarks>
    /// The variant is a fixed token such as `640.avif` or `1280.webp`, from the recipe's photo `variants`. The original is never served.
    /// The answer is private to the browser and may be cached for a year: send the photo's `version` as `v`, which changes when the photo does.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="variant">The size and format, such as `640.avif`.</param>
    /// <param name="v">The photo's version token. It only varies the address.</param>
    /// <response code="200">The image.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such recipe in it, the recipe has no photo that is ready, or the photo has no such variant.</response>
    [HttpGet("{variant}", Name = "GetRecipePhotoImage")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/avif", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> GetImage(
        Guid householdId,
        Guid recipeId,
        string variant,
        [FromQuery] string? v,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Blob>>(
            new GetRecipePhotoImage(HttpContext.GetCaller(), recipeId, variant),
            cancellationToken
        );
        if (read.IsFailed)
            return ToRefusal(read);

        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(read.Value.Content, read.Value.ContentType);
    }

    private static async Task<byte[]> ReadAsync(
        IFormFile? file,
        CancellationToken cancellationToken
    )
    {
        if (file is null || file.Length == 0)
            return [];
        if (file.Length > RecipePhotoRules.MaxBytes)
            return new byte[RecipePhotoRules.MaxBytes + 1];

        await using var stream = file.OpenReadStream();
        var content = new byte[file.Length];
        await stream.ReadExactlyAsync(content, cancellationToken);
        return content;
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            RecipePhotoInvalid invalid => StatusCode(
                Problems.RecipePhotoInvalid.Status,
                Problems.RecipePhotoInvalid.CreateProblemDetails(
                    invalid.Reason switch
                    {
                        RecipePhotoReason.Empty =>
                            "Send a photo in the part named file; it was missing or empty.",
                        RecipePhotoReason.Unsupported =>
                            "That picture cannot be used. Send a JPEG, PNG, WebP or HEIC photo.",
                        _ => "That file is not a photo. Send a JPEG, PNG, WebP or HEIC photo.",
                    }
                )
            ),
            StorageQuotaReached reached => StatusCode(
                Problems.StorageQuotaReached.Status,
                StorageRefusals.ToProblem(reached)
            ),
            RecipePhotoTooLarge => StatusCode(
                Problems.RecipePhotoTooLarge.Status,
                Problems.RecipePhotoTooLarge.CreateProblemDetails(
                    RecipePhotoSizeLimitAttribute.TooLargeDetail
                )
            ),
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails(
                    "There is no recipe with that id in this household."
                )
            ),
            NoSuchRecipePhoto => StatusCode(
                Problems.NoSuchRecipePhoto.Status,
                Problems.NoSuchRecipePhoto.CreateProblemDetails("The recipe has no such photo.")
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
