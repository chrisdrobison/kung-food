using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Web.Auth;
using KungFood.Web.PrintPages;
using KungFood.Web.PublicPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The print page of one recipe: a server-rendered page the browser prints or saves as a PDF.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class PrintedRecipesController(IMessageBus bus, PublicPageRenderer renderer)
    : ControllerBase
{
    /// <summary>Prints a recipe.</summary>
    /// <remarks>The recipe as HTML for the browser's print dialog, its ingredients worked out at a scale and in units as the recipe page shows them. Amounts written in the method stay as written.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="recipeId">The recipe's id.</param>
    /// <param name="scale">An exact amount to scale by, such as 3/2; the default is 1.</param>
    /// <param name="units">What the amounts are shown in; the default is US units.</param>
    /// <param name="photos">False leaves the recipe's photo out; the default is to show it.</param>
    /// <response code="200">The page, as HTML.</response>
    /// <response code="400">The scale is not an exact amount above 0, or the units are unknown.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such recipe in it.</response>
    [HttpGet("recipes/{recipeId:guid}/print", Name = "PrintRecipe")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<string>> Print(
        Guid householdId,
        Guid recipeId,
        [FromQuery] string? scale,
        [FromQuery] RecipeAmountView units = RecipeAmountView.Us,
        [FromQuery] bool photos = true,
        CancellationToken cancellationToken = default
    )
    {
        var read = await bus.InvokeAsync<Result<PrintableRecipe>>(
            new GetPrintableRecipe(HttpContext.GetCaller(), recipeId, scale, units),
            cancellationToken
        );
        if (read.HasError<RecipeScaleInvalid>())
            return StatusCode(
                Problems.RecipeScaleInvalid.Status,
                Problems.RecipeScaleInvalid.CreateProblemDetails(read.Errors[0].Message)
            );
        if (read.IsFailed)
            return StatusCode(
                Problems.NoSuchRecipe.Status,
                Problems.NoSuchRecipe.CreateProblemDetails(
                    "There is no recipe with that id in this household."
                )
            );

        PrintPageHeaders.Apply(Response);
        return Content(
            await renderer.RenderAsync<PrintRecipePage>(
                new()
                {
                    [nameof(PrintRecipePage.Model)] = PrintPageViews.BuildPrintRecipePage(
                        read.Value,
                        householdId,
                        units,
                        photos
                    ),
                }
            ),
            "text/html; charset=utf-8"
        );
    }
}
