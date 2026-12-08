using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Recipes;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>A household's recipes.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/recipes")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class RecipesController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the household's recipes.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The recipes by title.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "ListRecipes")]
    [ProducesResponseType<IReadOnlyList<RecipeListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<RecipeListItem>>> List(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var listed = await bus.InvokeAsync<IReadOnlyList<RecipeListing>>(
            new ListRecipes(HttpContext.Caller()),
            cancellationToken
        );
        return Ok((IReadOnlyList<RecipeListItem>)[.. listed.Select(r => r.ToListItem())]);
    }

    /// <summary>Reads one recipe with its groups, lines and steps.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The recipe, its groups, lines and steps in order.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("{recipeId:guid}", Name = "GetRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Get(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Recipe>>(
            new GetRecipe(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToDetail()) : Refused(read);
    }

    /// <summary>Creates a recipe from parts the caller has already structured.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The title, ingredient groups and step groups.</param>
    /// <response code="201">The new recipe.</response>
    /// <response code="400">A part is missing or not valid; the problem's field names it. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPost(Name = "CreateRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Create(
        Guid householdId,
        NewRecipe request,
        CancellationToken cancellationToken
    )
    {
        var created = await bus.InvokeAsync<Result<Recipe>>(
            request.ToCommand(HttpContext.Caller()),
            cancellationToken
        );
        return created.IsSuccess
            ? CreatedAtRoute(
                "GetRecipe",
                new { householdId, recipeId = created.Value.Id },
                created.Value.ToDetail()
            )
            : Refused(created);
    }

    /// <summary>Replaces a recipe's title, ingredient groups, lines and steps, in the order given.</summary>
    /// <remarks>
    /// A group, line or step that carries the id of one in this recipe keeps that id and may move to another group or place.
    /// One without an id is new. One the request leaves out is removed.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="request">The version the edit started from, the title, ingredient groups and step groups.</param>
    /// <response code="200">The updated recipe, with the next version.</response>
    /// <response code="400">A part is missing or not valid, or an id is not one of this recipe's or is used twice; the problem's field names it.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    /// <response code="409">The recipe changed since the version the edit started from. Read it again and redo the edit.</response>
    [HttpPut("{recipeId:guid}", Name = "UpdateRecipe")]
    [ProducesResponseType<RecipeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<RecipeDetail>> Update(
        Guid householdId,
        Guid recipeId,
        UpdatedRecipe request,
        CancellationToken cancellationToken
    )
    {
        var updated = await bus.InvokeAsync<Result<Recipe>>(
            request.ToCommand(HttpContext.Caller(), recipeId),
            cancellationToken
        );
        return updated.IsSuccess ? Ok(updated.Value.ToDetail()) : Refused(updated);
    }

    private ActionResult Refused(ResultBase result)
    {
        switch (result.Errors[0])
        {
            case RecipeInvalid refusal:
                var problem = Problems.RecipeInvalid.Refusing(
                    $"The recipe's {refusal.Field} {refusal.Reason}."
                );
                problem.Extensions["field"] = refusal.Field;
                return StatusCode(Problems.RecipeInvalid.Status, problem);
            case NoSuchRecipe:
                return StatusCode(
                    Problems.NoSuchRecipe.Status,
                    Problems.NoSuchRecipe.Refusing(
                        "There is no recipe with that id in this household."
                    )
                );
            case RecipeChanged:
                return StatusCode(
                    Problems.RecipeChanged.Status,
                    Problems.RecipeChanged.Refusing(
                        "The recipe was changed after the version this edit started from."
                    )
                );
            default:
                return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
