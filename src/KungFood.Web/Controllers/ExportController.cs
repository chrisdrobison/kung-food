using FluentResults;
using KungFood.Application.Export;
using KungFood.Application.Households;
using KungFood.Application.Recipes;
using KungFood.Web.Auth;
using KungFood.Web.Export;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Taking a household's recipes out: one recipe as a JSON-LD file, everything as a zip.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class ExportController(IMessageBus bus) : ControllerBase
{
    /// <summary>Downloads one recipe as a schema.org `Recipe` in JSON-LD.</summary>
    /// <remarks>
    /// The file names the recipe, its ingredients as written, its steps (in sections when the recipe has them), yield, times, tags as keywords and, for an imported recipe, its source address.
    /// What schema.org has no place for is under one `kungFood` key. The recipe's photo is not included. The answer is an attachment named after the recipe.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <response code="200">The JSON-LD file.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("recipes/{recipeId:guid}/export", Name = "ExportRecipe")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "application/ld+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> DownloadRecipe(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        var exported = await bus.InvokeAsync<Result<ExportedRecipeFile>>(
            new ExportRecipe(HttpContext.GetCaller(), recipeId),
            cancellationToken
        );
        if (exported.IsFailed)
            return ToRefusal(exported);

        Response.Headers.ContentDisposition = $"attachment; filename=\"{exported.Value.FileName}\"";
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(exported.Value.Content, exported.Value.ContentType);
    }

    /// <summary>Downloads everything the household keeps of its recipes as one zip.</summary>
    /// <remarks>
    /// The zip holds every recipe (a JSON-LD file), every kept version, every recipe photo, the cookbooks with their order, a README and a manifest with the counts.
    /// It is written to the response as it is read, so a large household does not wait for the whole archive, and it holds only this household's data.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The zip, named `kung-food-` and today's date.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("export", Name = "ExportHousehold")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "application/zip")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> DownloadHousehold(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var exported = await bus.InvokeAsync<Result>(
            new ExportHousehold(HttpContext.GetCaller(), (archive, cancel) =>
                ZipArchiveResponseWriter.WriteAsync(Response, archive, cancel)
            ),
            cancellationToken
        );
        return exported.IsSuccess ? new EmptyResult() : ToRefusal(exported);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            NoSuchRecipe => StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails(
                    "There is no recipe with that id in this household."
                )
            ),
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.CreateProblemDetails(Problems.NoSuchHouseholdDetail)
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
