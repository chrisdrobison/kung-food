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

    /// <summary>Lists the server's accounts, newest first, 50 to a page.</summary>
    /// <param name="search">Part of an email or display name, ignoring case. Empty lists everyone.</param>
    /// <param name="page">The page, from 1. A page past the end is empty.</param>
    /// <response code="200">The page, and how many accounts match in all.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("accounts", Name = "ListAdminAccounts")]
    [ProducesResponseType<AdminAccountList>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminAccountList>> Accounts(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default
    ) =>
        Ok(
            (
                await bus.InvokeAsync<Result<Domain.Admin.AdminAccountPage>>(
                    new ListAdminAccounts(search, page),
                    cancellationToken
                )
            ).Value.ToList()
        );
}
