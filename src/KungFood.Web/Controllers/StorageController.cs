using KungFood.Application.Storage;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>How much a household has stored.</summary>
[ApiController]
[Route("/api/households/{householdId:guid}/storage")]
[Authorize(Policy = HouseholdMemberPolicy.Name)]
public sealed class StorageController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the household's storage used.</summary>
    /// <remarks>Any member may read it. The total is exact, in bytes.</remarks>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The bytes the household's photos, files and archives take.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet(Name = "GetStorageUsed")]
    [ProducesResponseType<StorageUsedDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<StorageUsedDetail>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<StorageUsedSummary>(
                    new GetStorageUsed(HttpContext.GetCaller()),
                    cancellationToken
                )
            ).ToDetail()
        );
}
