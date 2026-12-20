using FluentResults;
using KungFood.Application.Accounts;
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

    /// <summary>Lists what instance admins did, newest first, 50 to a page.</summary>
    /// <param name="admin">Only the actions of this admin. Leave out for any.</param>
    /// <param name="target">Only the actions done to this target. Leave out for any. Given with <c>admin</c>, both must match.</param>
    /// <param name="page">The page, from 1. A page past the end is empty.</param>
    /// <response code="200">The page, and how many entries match in all.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("activity", Name = "ListAdminActions")]
    [ProducesResponseType<AdminActionList>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminActionList>> Activity(
        [FromQuery] Guid? admin,
        [FromQuery] Guid? target,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default
    ) =>
        Ok(
            (
                await bus.InvokeAsync<Result<Domain.Admin.AdminActionPage>>(
                    new ListAdminActions(admin, target, page),
                    cancellationToken
                )
            ).Value.ToList()
        );

    /// <summary>Makes an account an instance admin. Needs a sign-in of the last 5 minutes.</summary>
    /// <param name="id">The account's id.</param>
    /// <response code="204">The account is an admin now, or already was.</response>
    /// <response code="403">The session's sign-in is older than 5 minutes or of unknown time: sign in again and repeat.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such account.</response>
    [HttpPost("accounts/{id:guid}/admin", Name = "GrantAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Grant(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new GrantAdmin(User.AccountId(), id, await HttpContext.SignedInAtAsync()),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : Refused(result);
    }

    /// <summary>Takes instance admin from an account, the caller's own included. Needs a sign-in of the last 5 minutes.</summary>
    /// <param name="id">The account's id.</param>
    /// <response code="204">The account is not an admin now, or already was not.</response>
    /// <response code="403">The session's sign-in is older than 5 minutes or of unknown time: sign in again and repeat.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such account.</response>
    /// <response code="409">The account is the only admin.</response>
    [HttpDelete("accounts/{id:guid}/admin", Name = "RevokeAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new RevokeAdmin(User.AccountId(), id, await HttpContext.SignedInAtAsync()),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : Refused(result);
    }

    /// <summary>Disables an account: it cannot sign in, its open sessions end and its access tokens and OAuth connections are refused until it is enabled. Nothing is deleted.</summary>
    /// <param name="id">The account's id.</param>
    /// <response code="204">The account is disabled now, or already was.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such account.</response>
    /// <response code="409">The account is the caller's own, or the only enabled admin.</response>
    [HttpPost("accounts/{id:guid}/disabled", Name = "DisableAccount")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> Disable(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new DisableAccount(User.AccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : Refused(result);
    }

    /// <summary>Enables a disabled account: it signs in again and its access tokens and OAuth connections work again.</summary>
    /// <param name="id">The account's id.</param>
    /// <response code="204">The account is enabled now, or already was.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such account.</response>
    [HttpDelete("accounts/{id:guid}/disabled", Name = "EnableAccount")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> Enable(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new EnableAccount(User.AccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : Refused(result);
    }

    /// <summary>Reads who may create an account on this server.</summary>
    /// <response code="200">The mode.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("sign-ups", Name = "GetSignUps")]
    [ProducesResponseType<SignUps>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<SignUps>> GetSignUps(CancellationToken cancellationToken) =>
        Ok(
            new SignUps(
                (
                    await bus.InvokeAsync<Result<Domain.Admin.SignUpMode>>(
                        new GetSignUpMode(),
                        cancellationToken
                    )
                ).Value.ToContract()
            )
        );

    /// <summary>Sets who may create an account: anyone, or only a person with a household invitation. Saving the mode the server already has changes and records nothing.</summary>
    /// <param name="request">The mode to keep.</param>
    /// <response code="204">The mode is kept.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpPut("sign-ups", Name = "SetSignUps")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SetSignUps(SignUps request, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync<Result>(
            new SetSignUpMode(User.AccountId(), request.Mode.ToDomain()),
            cancellationToken
        );
        return NoContent();
    }

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            SignInAgain => StatusCode(
                Problems.SignInAgain.Status,
                Problems.SignInAgain.Refusing("Sign in again to continue.")
            ),
            LastAdmin => StatusCode(
                Problems.LastAdmin.Status,
                Problems.LastAdmin.Refusing("The server needs at least one admin.")
            ),
            DisableOwnAccount => StatusCode(
                Problems.DisableOwnAccount.Status,
                Problems.DisableOwnAccount.Refusing("You can't disable your own account.")
            ),
            NoSuchAccount => StatusCode(
                Problems.NoSuchAccount.Status,
                Problems.NoSuchAccount.Refusing("There is no account with that id.")
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
