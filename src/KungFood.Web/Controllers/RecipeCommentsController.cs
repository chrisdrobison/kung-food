using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.RecipeComments;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The comments on the household's own recipes, in the cookbooks it has and shares.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class RecipeCommentsController(IMessageBus bus) : ControllerBase
{
    private const string InCookbook =
        "cookbooks/{cookbookId:guid}/recipes/{recipeId:guid}/comments";

    /// <summary>Reads the comments on a recipe, one part for each cookbook that holds it.</summary>
    /// <remarks>A cookbook has a part when it is shared with a household, or has comments on this recipe. Comments on a recipe that has since been taken out of a cookbook are not shown.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The parts by cookbook name, each with its comments oldest first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("recipes/{recipeId:guid}/comments", Name = "ListRecipeComments")]
    [ProducesResponseType<IReadOnlyList<RecipeConversation>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeConversation>>> List(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<
            Result<IReadOnlyList<Domain.RecipeComments.RecipeConversation>>
        >(new ListRecipeComments(HttpContext.GetCaller(), recipeId), cancellationToken);
        return listed.IsSuccess
            ? Ok((IReadOnlyList<RecipeConversation>)[.. listed.Value.Select(c => c.ToItem())])
            : ToRefusal(listed);
    }

    /// <summary>Comments on a recipe in one of the household's cookbooks.</summary>
    /// <remarks>Any member. Every household that has the cookbook sees it, with the signed-in person's name and the household's. It cannot be edited, only deleted.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The text.</param>
    /// <response code="201">The comment as it is now listed.</response>
    /// <response code="400">The request header is missing, or the text is blank or too long: `reason` is `blank` or `too-long`. Nothing was saved.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such cookbook in it, or the recipe is not in the cookbook.</response>
    [HttpPost(InCookbook, Name = "CommentOnRecipe")]
    [ProducesResponseType<RecipeCommentItem>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeCommentItem>> Comment(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        NewRecipeComment request,
        CancellationToken cancellationToken
    )
    {
        var written = await bus.InvokeAsync<Result<Domain.RecipeComments.RecipeCommentView>>(
            new CommentOnRecipe(HttpContext.GetCaller(), cookbookId, recipeId, request.Text),
            cancellationToken
        );
        return written.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, written.Value.ToItem())
            : ToRefusal(written);
    }

    /// <summary>Deletes a comment on a recipe in one of the household's cookbooks, whoever wrote it.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="commentId">The comment's id.</param>
    /// <response code="204">The comment is gone for everyone who has the cookbook.</response>
    /// <response code="400">The request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, no such cookbook in it, the recipe is not in the cookbook, or the recipe has no such comment in it.</response>
    [HttpDelete(InCookbook + "/{commentId:guid}", Name = "DeleteRecipeComment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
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
            new DeleteRecipeComment(HttpContext.GetCaller(), cookbookId, recipeId, commentId),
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
                    "There is no cookbook with that id in this household."
                )
            ),
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails(
                    "There is no recipe with that id in this household, or it is not in the cookbook."
                )
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }
}
