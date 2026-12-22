using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.RecipeComments;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The comments on the recipes of cookbooks other households share with the household.</summary>
[ApiController]
[Route(
    "/api/households/{householdId:guid}/shared-cookbooks/{cookbookId:guid}/recipes/{recipeId:guid}/comments"
)]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class SharedRecipeCommentsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the comments on a recipe of a cookbook shared with the household.</summary>
    /// <remarks>Whatever the household's role. Every household that has the cookbook sees the same comments.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The comments, oldest first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, or the recipe is not in the cookbook.</response>
    [HttpGet(Name = "ListSharedRecipeComments")]
    [ProducesResponseType<IReadOnlyList<RecipeCommentItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeCommentItem>>> List(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<RecipeCommentView>>>(
            new ListSharedRecipeComments(HttpContext.GetCaller(), cookbookId, recipeId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok((IReadOnlyList<RecipeCommentItem>)[.. listed.Value.Select(c => c.ToItem())])
            : ToRefusal(listed);
    }

    /// <summary>Comments on a recipe of a cookbook shared with the household.</summary>
    /// <remarks>For a household that may comment or edit. Everyone who has the cookbook sees it, with the signed-in person's name and their household's. It cannot be edited, only deleted.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The text.</param>
    /// <response code="201">The comment as it is now listed.</response>
    /// <response code="400">The request header is missing, or the text is blank or too long: `reason` is `blank` or `too-long`. Nothing was saved.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The household may read the cookbook, not comment on it.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, or the recipe is not in the cookbook.</response>
    [HttpPost(Name = "CommentOnSharedRecipe")]
    [ProducesResponseType<RecipeCommentItem>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeCommentItem>> Comment(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        NewRecipeComment request,
        CancellationToken cancellationToken
    )
    {
        var written = await bus.InvokeAsync<Result<RecipeCommentView>>(
            new CommentOnSharedRecipe(HttpContext.GetCaller(), cookbookId, recipeId, request.Text),
            cancellationToken
        );
        return written.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, written.Value.ToItem())
            : ToRefusal(written);
    }

    /// <summary>Deletes a comment the signed-in person wrote.</summary>
    /// <remarks>Also after the household's role became read-only. Someone else's comment is not theirs to delete.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="commentId">The comment's id.</param>
    /// <response code="204">The comment is gone for everyone who has the cookbook.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">Someone else wrote the comment.</response>
    /// <response code="404">There is no such household, the cookbook is not shared with it, the recipe is not in the cookbook, or the recipe has no such comment in it.</response>
    [HttpDelete("{commentId:guid}", Name = "DeleteSharedRecipeComment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Delete(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        Guid commentId,
        CancellationToken cancellationToken
    )
    {
        var deleted = await bus.InvokeAsync<Result>(
            new DeleteSharedRecipeComment(HttpContext.GetCaller(), cookbookId, recipeId, commentId),
            cancellationToken
        );
        return deleted.IsSuccess ? NoContent() : ToRefusal(deleted);
    }

    private ActionResult ToRefusal(ResultBase result)
    {
        if (RecipeCommentRefusals.ToResult(result.Errors[0]) is { } refusal)
            return refusal;

        return result.Errors[0] switch
        {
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
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }
}
