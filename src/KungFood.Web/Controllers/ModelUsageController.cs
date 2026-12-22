using KungFood.Application.Models;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>What a household has spent on model calls this month against its monthly cap.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/model-usage")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class ModelUsageController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the household's model usage this calendar month (UTC).</summary>
    /// <remarks>Any member may read it. The amounts are US dollars, the unit the cap is set in, and are not rounded.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The spend, the cap, the number of calls and when the month ends.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "GetModelUsage")]
    [ProducesResponseType<ModelUsageDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<ModelUsageDetail>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<ModelUsageSummary>(
                    new GetModelUsage(HttpContext.GetCaller()),
                    cancellationToken
                )
            ).ToDetail()
        );
}
