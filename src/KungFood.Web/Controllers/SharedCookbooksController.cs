using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookbookSharing;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The cookbooks of other households that the household reads. Nothing here changes them.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/shared-cookbooks")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class SharedCookbooksController(IMessageBus bus) : ControllerBase
{
    private const string PhotoRoute = "{cookbookId:guid}/recipes/{recipeId:guid}/photo/{variant}";

    /// <summary>Adds the cookbook a link was made for to the household, to read.</summary>
    /// <remarks>A household that already reads the cookbook gets it again and the link is not used up.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The token from the link.</param>
    /// <response code="200">The cookbook, as a list shows it.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">The token is unknown, expired, already used or withdrawn: all the same response. Or there is no such household.</response>
    /// <response code="409">The cookbook is the household's own. The link is not used up.</response>
    [HttpPost("accept", Name = "AcceptCookbookShare")]
    [ProducesResponseType<SharedCookbookListItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<SharedCookbookListItem>> Accept(
        Guid householdId,
        CookbookShareToken request,
        CancellationToken cancellationToken
    )
    {
        var accepted = await bus.InvokeAsync<Result<SharedCookbookListing>>(
            new AcceptCookbookShare(HttpContext.Caller(), request.Token),
            cancellationToken
        );
        return accepted.IsSuccess ? Ok(accepted.Value.ToListItem()) : Refused(accepted);
    }

    /// <summary>Lists the cookbooks of other households that the household reads.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The cookbooks by name, each with how many recipes it holds and the household that has it.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "ListSharedCookbooks")]
    [ProducesResponseType<IReadOnlyList<SharedCookbookListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<SharedCookbookListItem>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<IReadOnlyList<SharedCookbookListing>>(
            new ListSharedCookbooks(HttpContext.Caller()),
            cancellationToken
        );
        return Ok((IReadOnlyList<SharedCookbookListItem>)[.. listed.Select(c => c.ToListItem())]);
    }

    /// <summary>Reads a cookbook shared with the household, with its recipes as they are now.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The cookbook and its recipes in its order, without tags or when they were last cooked.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the cookbook is not shared with it.</response>
    [HttpGet("{cookbookId:guid}", Name = "GetSharedCookbook")]
    [ProducesResponseType<SharedCookbookDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<SharedCookbookDetail>> Get(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<SharedCookbookContents>>(
            new GetSharedCookbook(HttpContext.Caller(), cookbookId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : Refused(read);
    }

    /// <summary>Stops the household reading a cookbook. The cookbook itself is not changed.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="204">The household no longer reads the cookbook. It needs a new link to read it again.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the cookbook is not shared with it.</response>
    [HttpDelete("{cookbookId:guid}", Name = "LeaveSharedCookbook")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Leave(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var left = await bus.InvokeAsync<Result>(
            new LeaveSharedCookbook(HttpContext.Caller(), cookbookId),
            cancellationToken
        );
        return left.IsSuccess ? NoContent() : Refused(left);
    }

    /// <summary>Reads a recipe of a cookbook shared with the household.</summary>
    /// <remarks>Without its cook log, tags, versions or how it came in; only the web address it was imported from is kept. Foods an eater of this household does not eat are marked.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The recipe as it is now.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, or the recipe is not in the cookbook.</response>
    [HttpGet("{cookbookId:guid}/recipes/{recipeId:guid}", Name = "GetSharedRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> GetRecipe(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Domain.Recipes.Recipe>>(
            new GetSharedRecipe(HttpContext.Caller(), cookbookId, recipeId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : Refused(read);
    }

    /// <summary>Reads one sized copy of the photo of a recipe of a shared cookbook.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="variant">The size and format, such as `640.avif`.</param>
    /// <param name="v">The photo's version token. It only varies the address.</param>
    /// <response code="200">The image.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, the recipe is not in the cookbook, it has no photo that is ready, or the photo has no such variant.</response>
    [HttpGet(PhotoRoute, Name = "GetSharedRecipePhotoImage")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/avif", "image/webp")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> GetPhotoImage(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        string variant,
        [FromQuery] string? v,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Blob>>(
            new GetSharedRecipePhotoImage(HttpContext.Caller(), cookbookId, recipeId, variant),
            cancellationToken
        );
        if (read.IsFailed)
            return Refused(read);

        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(read.Value.Content, read.Value.ContentType);
    }

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            CookbookShareNotUsable => StatusCode(
                Problems.CookbookShareNotUsable.Status,
                Problems.CookbookShareNotUsable.Refusing(
                    "That link cannot be used. It may have expired, been used or been withdrawn."
                )
            ),
            CookbookAlreadyYours => StatusCode(
                Problems.CookbookAlreadyYours.Status,
                Problems.CookbookAlreadyYours.Refusing(
                    "That cookbook is already your household's own."
                )
            ),
            NoSuchCookbook => StatusCode(
                Problems.NoSuchCookbook.Status,
                Problems.NoSuchCookbook.Refusing(
                    "No cookbook with that id is shared with this household."
                )
            ),
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.Refusing("That recipe is not in the cookbook.")
            ),
            NoSuchRecipePhoto => StatusCode(
                Problems.NoSuchRecipePhoto.Status,
                Problems.NoSuchRecipePhoto.Refusing("The recipe has no such photo.")
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
