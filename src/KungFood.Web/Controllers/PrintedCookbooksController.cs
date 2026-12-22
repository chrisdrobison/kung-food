using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Web.Auth;
using KungFood.Web.PrintPages;
using KungFood.Web.PublicPages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The print page of a household's cookbook: a server-rendered page the browser prints or saves as a PDF.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class PrintedCookbooksController(IMessageBus bus, PublicPageRenderer renderer)
    : ControllerBase
{
    /// <summary>Prints a cookbook.</summary>
    /// <remarks>A title page, a contents list, then each recipe on its own page, as HTML for the browser's print dialog. Every line is as it was written.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="cookbookId">The cookbook's id.</param>
    /// <param name="photos">False leaves the recipes' photos out; the default is to show them.</param>
    /// <response code="200">The page, as HTML.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or no such cookbook in it. A cookbook shared with the household is not in it.</response>
    [HttpGet("cookbooks/{cookbookId:guid}/print", Name = "PrintCookbook")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<string>> Print(
        Guid householdId,
        Guid cookbookId,
        [FromQuery] bool photos = true,
        CancellationToken cancellationToken = default
    )
    {
        var read = await bus.InvokeAsync<Result<PrintableCookbook>>(
            new GetPrintableCookbook(HttpContext.GetCaller(), cookbookId),
            cancellationToken
        );
        if (read.IsFailed)
            return StatusCode(
                Problems.NoSuchCookbook.Status,
                Problems.NoSuchCookbook.CreateProblemDetails(
                    "There is no cookbook with that id in this household."
                )
            );

        PrintPageHeaders.Apply(Response);
        return Content(
            await renderer.RenderAsync<PrintCookbookPage>(
                new()
                {
                    [nameof(PrintCookbookPage.Model)] = PrintPageViews.BuildPrintCookbook(
                        read.Value,
                        householdId,
                        photos
                    ),
                }
            ),
            "text/html; charset=utf-8"
        );
    }
}
