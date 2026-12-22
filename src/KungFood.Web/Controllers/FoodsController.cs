using FluentResults;
using KungFood.Application.Foods;
using KungFood.Contracts;
using KungFood.Domain.Foods;
using KungFood.Kitchen;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The shared catalogue of known foods and the other names they go by.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/foods")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class FoodsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Finds catalogue foods by name.</summary>
    /// <remarks>
    /// A food is found by its name or any other name it goes by: names that are the text come first, then those that start with it, then
    /// those with a word that starts with it, then those that contain it; among equals a food's own name comes before its other names.
    /// Case, accents and plurals do not matter. When no name holds the text, the food a recipe line with that text is about is found.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="q">What to search for. Absent or blank finds nothing.</param>
    /// <response code="200">At most 20 foods, best match first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "SearchFoods")]
    [ProducesResponseType<IReadOnlyList<FoundFoodDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<FoundFoodDetail>>> Search(
        Guid householdId,
        [FromQuery] string? q,
        CancellationToken cancellationToken
    )
    {
        var found = await bus.InvokeAsync<Result<IReadOnlyList<FoodMatch>>>(
            new SearchFoods(HttpContext.GetCaller(), q ?? ""),
            cancellationToken
        );
        return Ok((IReadOnlyList<FoundFoodDetail>)[.. found.Value.Select(f => f.ToDetail())]);
    }

    /// <summary>Sets what one measure of a food weighs in the household's kitchen.</summary>
    /// <remarks>
    /// The weight replaces USDA's in every recipe of the household and in no other household's. A volume weight (`cup`, `tbsp`, `tsp`, `floz`) is a density and replaces every USDA volume weight of the food with the same preparation, and the household's own volume weight for that preparation, whatever volume measure it was set in. A count weight replaces only the weight with the same measure and preparation. A weight USDA has nothing like is added.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="foodId">The catalogue food's id.</param>
    /// <param name="request">The measure, the preparation and the grams for one of the measure.</param>
    /// <response code="200">The weight as kept.</response>
    /// <response code="400">The measure or preparation is not one we know, or the grams are not a decimal with at most one decimal place (`household-weight-invalid`), or the grams are not plausible: a volume weight is 0.1 to 2.0 g per mL, a count weight is above 0 and at most 5000 g (`household-weight-out-of-range`). Nothing is changed. Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the catalogue has no such food (`no-such-food`).</response>
    [HttpPut("{foodId}/weights", Name = "SetHouseholdFoodWeight")]
    [ProducesResponseType<HouseholdFoodWeightDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdFoodWeightDetail>> SetWeight(
        Guid householdId,
        string foodId,
        HouseholdFoodWeightChanges request,
        CancellationToken cancellationToken
    )
    {
        var saved = await bus.InvokeAsync<Result<HouseholdFoodWeight>>(
            new SetHouseholdFoodWeight(
                HttpContext.GetCaller(),
                foodId,
                request.Measure,
                request.Preparation,
                request.Grams
            ),
            cancellationToken
        );
        return saved.IsSuccess ? Ok(saved.Value.ToDetail()) : ToRefusal(saved.Errors[0]);
    }

    /// <summary>Takes back the household's weight of a food, so USDA's applies again.</summary>
    /// <remarks>For a volume measure it removes the household's volume weight of the food and preparation, whatever volume measure it was set in. Removing a weight the household has not set is not an error.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="foodId">The catalogue food's id.</param>
    /// <param name="measure">The measure.</param>
    /// <param name="preparation">The preparation, or none.</param>
    /// <response code="204">The weight is gone, or there was none.</response>
    /// <response code="400">The measure or preparation is not one we know (`household-weight-invalid`). Or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household.</response>
    [HttpDelete("{foodId}/weights", Name = "RemoveHouseholdFoodWeight")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> RemoveWeight(
        Guid householdId,
        string foodId,
        [FromQuery] string measure,
        [FromQuery] string? preparation,
        CancellationToken cancellationToken
    )
    {
        var removed = await bus.InvokeAsync<Result>(
            new RemoveHouseholdFoodWeight(HttpContext.GetCaller(), foodId, measure, preparation),
            cancellationToken
        );
        return removed.IsSuccess ? NoContent() : ToRefusal(removed.Errors[0]);
    }

    private ActionResult ToRefusal(IError error) =>
        error switch
        {
            NoSuchFood => StatusCode(
                Problems.NoSuchFood.Status,
                Problems.NoSuchFood.CreateProblemDetails("The catalogue has no food with that id.")
            ),
            HouseholdFoodWeightInvalid => StatusCode(
                Problems.HouseholdWeightInvalid.Status,
                Problems.HouseholdWeightInvalid.CreateProblemDetails(
                    "Give a measure and preparation we know, and grams as a decimal with at most one decimal place."
                )
            ),
            HouseholdFoodWeightOutOfRange => StatusCode(
                Problems.HouseholdWeightOutOfRange.Status,
                Problems.HouseholdWeightOutOfRange.CreateProblemDetails(
                    "That weight is not plausible. A volume weighs 0.1 to 2.0 g per mL; a count weighs more than 0 and at most 5000 g."
                )
            ),
            _ => ModelRefusals.ToProblem(error) is { Status: { } status } model
                ? StatusCode(status, model)
                : StatusCode(StatusCodes.Status500InternalServerError),
        };
}
