using FluentResults;
using KungFood.Application.Foods;
using KungFood.Contracts;
using KungFood.Domain.Foods;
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
    /// those with a word that starts with it, then those that contain it. Case, accents and plurals do not matter.
    /// </remarks>
    /// <param name="householdId">The household's id.</param>
    /// <param name="q">What to search for. Absent or blank finds nothing.</param>
    /// <response code="200">At most 20 foods, best match first.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "SearchFoods")]
    [ProducesResponseType<IReadOnlyList<KnownFoodDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<KnownFoodDetail>>> Search(
        Guid householdId,
        [FromQuery] string? q,
        CancellationToken cancellationToken
    )
    {
        var found = await bus.InvokeAsync<Result<IReadOnlyList<Food>>>(
            new SearchFoods(HttpContext.Caller(), q ?? ""),
            cancellationToken
        );
        return Ok((IReadOnlyList<KnownFoodDetail>)[.. found.Value.Select(f => f.ToDetail())]);
    }
}
