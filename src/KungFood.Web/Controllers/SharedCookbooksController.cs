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

/// <summary>The cookbooks of other households that the household reads, and, where it may edit one, its recipes and their order.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/shared-cookbooks")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class SharedCookbooksController(IMessageBus bus) : ControllerBase
{
    private const string RecipeRoute = "{cookbookId:guid}/recipes/{recipeId:guid}";
    private const string PhotoRoute = RecipeRoute + "/photo/{variant}";

    /// <summary>Adds the cookbook a link was made for to the household, to read.</summary>
    /// <remarks>A household that already reads the cookbook, by this link or another, gets it again and no link is used up.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The token from the link.</param>
    /// <response code="200">The cookbook, as a list shows it.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">The token is unknown, expired, already used by another household or withdrawn: all the same response. Or there is no such household.</response>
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
            new AcceptCookbookShare(HttpContext.GetCaller(), request.Token),
            cancellationToken
        );
        return accepted.IsSuccess ? Ok(accepted.Value.ToListItem()) : ToRefusal(accepted);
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
            new ListSharedCookbooks(HttpContext.GetCaller()),
            cancellationToken
        );
        return Ok((IReadOnlyList<SharedCookbookListItem>)[.. listed.Select(c => c.ToListItem())]);
    }

    /// <summary>Reads a cookbook shared with the household, with its recipes as they are now.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <response code="200">The cookbook and its recipes in its order, without tags or when they were last cooked, and what the household may do with it.</response>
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
            new GetSharedCookbook(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read);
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
            new LeaveSharedCookbook(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        return left.IsSuccess ? NoContent() : ToRefusal(left);
    }

    /// <summary>Reads a recipe of a cookbook shared with the household.</summary>
    /// <remarks>Without its cook log, tags, versions or how it came in; only the web address it was imported from is kept. Foods an eater of this household does not eat are marked.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The recipe as it is now.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, or the recipe is not in the cookbook.</response>
    [HttpGet(RecipeRoute, Name = "GetSharedRecipe")]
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
            new GetSharedRecipe(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : ToRefusal(read);
    }

    /// <summary>Saves a recipe of a cookbook the household may edit as the recipe's next version.</summary>
    /// <remarks>
    /// As `PUT recipes/{recipeId}` does for the household's own recipes, with the save made by the signed-in person, so the household that has the recipe sees their name in its history.
    /// Tags in the request are ignored: the household is never shown the recipe's tags, so the recipe keeps the ones it has. The photo, the web address it came from and the cook log are not touched.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The version the edit started from, the title, ingredient groups and step groups.</param>
    /// <response code="200">The saved recipe with the next version, as `GET` on the same address shows it.</response>
    /// <response code="400">A part is missing or not valid, or an id is not one of this recipe's or is used twice; the problem's field names it.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The household may read the cookbook, not change it.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, or the recipe is not in the cookbook.</response>
    /// <response code="409">The recipe changed since the version the edit started from. Read it again and redo the edit.</response>
    [HttpPut(RecipeRoute, Name = "UpdateSharedRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> UpdateRecipe(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        RecipeUpdate request,
        CancellationToken cancellationToken
    )
    {
        var saved = await bus.InvokeAsync<Result<Domain.Recipes.Recipe>>(
            request.ToSharedCommand(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return saved.IsSuccess ? Ok(saved.Value.ToDetail()) : ToRefusal(saved);
    }

    /// <summary>Saves a copy of a recipe of a cookbook shared with the household as a new recipe of the household.</summary>
    /// <remarks>
    /// Any member may, whether the cookbook is shared to read or to edit. The household that has the recipe is not asked or told.
    /// The copy is at version 1, saved by the signed-in person, with no tags, cook log or earlier versions, and in no cookbook. It names the household and links to the original in `copiedFrom`.
    /// Its photo is made from the largest WebP size of the original's, never from the uploaded file, and only when that photo is ready. Saving again makes another copy.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="201">The new recipe, as `GET` on its own address shows it; `Location` is that address.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, or the recipe is not in the cookbook. Nothing was saved.</response>
    [HttpPost(RecipeRoute + "/copy", Name = "SaveCopyOfSharedRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> SaveCopy(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var copied = await bus.InvokeAsync<Result<Domain.Recipes.Recipe>>(
            new SaveCopyOfSharedRecipe(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return copied.IsSuccess
            ? CreatedAtRoute(
                "GetRecipe",
                new { householdId, recipeId = copied.Value.Id },
                copied.Value.ToDetail()
            )
            : ToRefusal(copied);
    }

    /// <summary>Takes a recipe out of a cookbook the household may edit.</summary>
    /// <remarks>The recipe stays in the household that has it, and the household cannot put it back. A recipe that is not in the cookbook is left as it is.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="204">The recipe is not in the cookbook.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The household may read the cookbook, not change it.</response>
    /// <response code="404">There is no such household, or the cookbook is not shared with it.</response>
    [HttpDelete(RecipeRoute, Name = "TakeRecipeOutOfSharedCookbook")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> TakeRecipeOut(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var taken = await bus.InvokeAsync<Result>(
            new TakeRecipeOutOfSharedCookbook(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return taken.IsSuccess ? NoContent() : ToRefusal(taken);
    }

    /// <summary>Sets the order of the recipes and sections of a cookbook the household may edit.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="request">The recipes in no section, then each section with its recipes: every recipe and every section the cookbook holds, each once.</param>
    /// <response code="204">The cookbook lists its recipes and sections in that order, for both households.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The household may read the cookbook, not change it.</response>
    /// <response code="404">There is no such household, or the cookbook is not shared with it.</response>
    /// <response code="409">The ids are not exactly the recipes and sections the cookbook holds now, each once. Nothing changed.</response>
    [HttpPut("{cookbookId:guid}/order", Name = "SetSharedCookbookOrder")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> SetOrder(
        Guid householdId,
        Guid cookbookId,
        CookbookOrder request,
        CancellationToken cancellationToken
    )
    {
        var ordered = await bus.InvokeAsync<Result>(
            new SetSharedCookbookOrder(
                HttpContext.GetCaller(),
                cookbookId,
                request.RecipeIds ?? [],
                request.ToDomain()
            ),
            cancellationToken
        );
        return ordered.IsSuccess ? NoContent() : ToRefusal(ordered);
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
            new GetSharedRecipePhotoImage(HttpContext.GetCaller(), cookbookId, recipeId, variant),
            cancellationToken
        );
        if (read.IsFailed)
            return ToRefusal(read);

        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(read.Value.Content, read.Value.ContentType);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            var error when RecipeRefusals.ToProblem(error) is { } problem => StatusCode(
                problem.Status!.Value,
                problem
            ),
            CookbookReadOnly => StatusCode(
                Problems.CookbookReadOnly.Status,
                Problems.CookbookReadOnly.CreateProblemDetails(
                    "Your household can read this cookbook, not change it."
                )
            ),
            CookbookOrderMismatch => StatusCode(
                Problems.CookbookOrderMismatch.Status,
                Problems.CookbookOrderMismatch.CreateProblemDetails(
                    "That order is not exactly the recipes and sections the cookbook holds now, each once."
                )
            ),
            CookbookShareNotUsable => StatusCode(
                Problems.CookbookShareNotUsable.Status,
                Problems.CookbookShareNotUsable.CreateProblemDetails(
                    "That link cannot be used. It may have expired, been used or been withdrawn."
                )
            ),
            CookbookAlreadyYours => StatusCode(
                Problems.CookbookAlreadyYours.Status,
                Problems.CookbookAlreadyYours.CreateProblemDetails(
                    "That cookbook is already your household's own."
                )
            ),
            NoSuchCookbook => StatusCode(
                Problems.NoSuchCookbook.Status,
                Problems.NoSuchCookbook.CreateProblemDetails(
                    "No cookbook with that id is shared with this household."
                )
            ),
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails("That recipe is not in the cookbook.")
            ),
            NoSuchRecipePhoto => StatusCode(
                Problems.NoSuchRecipePhoto.Status,
                Problems.NoSuchRecipePhoto.CreateProblemDetails("The recipe has no such photo.")
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
