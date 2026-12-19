using FluentResults;
using KungFood.Application.Admin;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The back office of the server, for instance admins only.</summary>
[ApiController]
[Route("/api/admin")]
[Authorize(Policy = InstanceAdminPolicy.Name)]
public sealed class AdminController(IMessageBus bus) : ControllerBase
{
    /// <summary>Reads the counts the admin Overview page shows.</summary>
    /// <response code="200">The counts.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("overview", Name = "GetAdminOverview")]
    [ProducesResponseType<AdminOverview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminOverview>> Overview(CancellationToken cancellationToken) =>
        Ok(
            (
                await bus.InvokeAsync<Result<AdminOverviewSummary>>(
                    new GetAdminOverview(),
                    cancellationToken
                )
            ).Value.ToDetail()
        );
}
