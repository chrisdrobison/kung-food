using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Contracts;
using KungFood.Web.Auth;
using KungFood.Web.Hosting;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>The back office of the server, for instance admins only.</summary>
[ApiController]
[Route("/api/admin")]
[Authorize(Policy = InstanceAdminPolicy.Name)]
public sealed class AdminController(
    IMessageBus bus,
    SignInAvailability providers,
    IConfiguration configuration
) : ControllerBase
{
    /// <summary>Reads the counts the admin Overview page shows.</summary>
    /// <response code="200">The counts.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("overview", Name = "GetAdminOverview")]
    [ProducesResponseType<AdminOverview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminOverview>> GetOverview(
        CancellationToken cancellationToken
    ) =>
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
    public async Task<ActionResult<AdminAccountList>> ListAccounts(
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
            ).Value.ToAccountList()
        );

    /// <summary>Lists the server's households with their size and what they spent on models this month, 50 to a page. Never shows a household's content.</summary>
    /// <param name="search">Part of a household's name or a member's email, ignoring case. Empty lists every household.</param>
    /// <param name="sort"><c>newest</c> (the default): created newest first, unknown last. <c>spend</c>: spent this month, highest first. <c>storage</c>: storage used, highest first.</param>
    /// <param name="page">The page, from 1. A page past the end is empty.</param>
    /// <response code="200">The page, and how many households match in all.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("households", Name = "ListAdminHouseholds")]
    [ProducesResponseType<AdminHouseholdList>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminHouseholdList>> ListHouseholds(
        [FromQuery] string? search,
        [FromQuery] string? sort,
        [FromQuery] int page = 1,
        CancellationToken cancellationToken = default
    ) =>
        Ok(
            (
                await bus.InvokeAsync<Result<Domain.Admin.AdminHouseholdPage>>(
                    new ListAdminHouseholds(
                        search,
                        sort?.ToLowerInvariant() switch
                        {
                            "spend" => Domain.Admin.AdminHouseholdSort.Spend,
                            "storage" => Domain.Admin.AdminHouseholdSort.Storage,
                            _ => Domain.Admin.AdminHouseholdSort.Newest,
                        },
                        page
                    ),
                    cancellationToken
                )
            ).Value.ToHouseholdList()
        );

    /// <summary>Reads one household as the list shows it, also when it is suspended or being deleted. Never shows its content.</summary>
    /// <param name="id">The household's id.</param>
    /// <response code="200">The household.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpGet("households/{id:guid}", Name = "GetAdminHousehold")]
    [ProducesResponseType<AdminHousehold>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminHousehold>> GetHousehold(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<Domain.Admin.AdminHousehold>>(
            new GetAdminHousehold(id),
            cancellationToken
        );
        return result.IsSuccess ? Ok(result.Value.ToDetail()) : ToRefusal(result);
    }

    /// <summary>Suspends a household: its members cannot open it, and its share links, public cookbooks, cookbook shares, calendar feed and MCP connections stop answering. Nothing is deleted. A household already suspended changes and records nothing.</summary>
    /// <param name="id">The household's id.</param>
    /// <response code="204">The household is suspended now, or already was.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpPut("households/{id:guid}/suspended", Name = "SuspendHousehold")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SuspendHousehold(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new SuspendHousehold(User.GetAccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Resumes a suspended household: its members open it again and everything it shared works again. A household that is not suspended changes and records nothing.</summary>
    /// <param name="id">The household's id.</param>
    /// <response code="204">The household is not suspended now, or was not.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpDelete("households/{id:guid}/suspended", Name = "ResumeHousehold")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> ResumeHousehold(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new ResumeHousehold(User.GetAccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Deletes a suspended household and everything in it: its recipes, photos, files, cookbooks, plans, lists and pantry. Its members keep their accounts, and copies other households saved stay. It cannot be undone. The household is marked as being deleted and a background job does the work; asking again for one being deleted starts the job again. Needs a sign-in of the last 5 minutes.</summary>
    /// <param name="id">The household's id.</param>
    /// <param name="request">The household's name, to confirm.</param>
    /// <response code="202">The household is being deleted.</response>
    /// <response code="400">The name is not the household's name.</response>
    /// <response code="403">The session's sign-in is older than 5 minutes or of unknown time: sign in again and repeat.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    /// <response code="409">The household is not suspended.</response>
    [HttpPost("households/{id:guid}/deletion", Name = "DeleteHousehold")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> DeleteHousehold(
        Guid id,
        AdminHouseholdDeletionRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new DeleteSuspendedHousehold(
                User.GetAccountId(),
                id,
                request.Name,
                await HttpContext.ReadSignedInAtAsync()
            ),
            cancellationToken
        );
        return result.IsSuccess ? Accepted() : ToRefusal(result);
    }

    /// <summary>Gives a household its own monthly model budget. 0 turns built-in AI off for it. Saving the budget it already has changes and records nothing.</summary>
    /// <param name="id">The household's id.</param>
    /// <param name="request">The budget, from 0 to 10000 US dollars, in whole cents.</param>
    /// <response code="204">The household has that budget now, or already had.</response>
    /// <response code="400">The budget is not from $0 to $10,000 in whole cents.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpPut("households/{id:guid}/budget", Name = "SetHouseholdBudget")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SetHouseholdBudget(
        Guid id,
        AdminHouseholdBudget request,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new SetHouseholdModelBudget(User.GetAccountId(), id, request.Usd),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Takes a household's own budget away, so it has the server's default. A household with none changes and records nothing.</summary>
    /// <param name="id">The household's id.</param>
    /// <response code="204">The household has the server's default now, or already had.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpDelete("households/{id:guid}/budget", Name = "ClearHouseholdBudget")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> ClearHouseholdBudget(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new SetHouseholdModelBudget(User.GetAccountId(), id, null),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Gives a household its own storage quota, or no limit. Saving the quota it already has changes and records nothing.</summary>
    /// <param name="id">The household's id.</param>
    /// <param name="request">The quota in whole megabytes, from 1 to 1048576; null is no limit.</param>
    /// <response code="204">The household has that quota now, or already had.</response>
    /// <response code="400">The quota is not from 1 MB to 1,048,576 MB.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpPut("households/{id:guid}/storage-quota", Name = "SetHouseholdStorageQuota")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SetHouseholdStorageQuota(
        Guid id,
        AdminHouseholdStorageQuota request,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new SetHouseholdStorageQuota(User.GetAccountId(), id, request.Mb),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Takes a household's own storage quota away, so it has the server's default. A household with none changes and records nothing.</summary>
    /// <param name="id">The household's id.</param>
    /// <response code="204">The household has the server's default now, or already had.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such household.</response>
    [HttpDelete("households/{id:guid}/storage-quota", Name = "ClearHouseholdStorageQuota")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> ClearHouseholdStorageQuota(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new ClearHouseholdStorageQuota(User.GetAccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Reads the settings of the whole server that an admin can change.</summary>
    /// <response code="200">The settings. The model budget is the saved default, else <c>Models:MonthlyCapUsd</c>; the storage quota is the saved default, else <c>Storage:HouseholdQuotaMb</c>; the model ceiling is null when none is saved.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("settings", Name = "GetAdminSettings")]
    [ProducesResponseType<AdminSettings>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminSettings>> GetSettings(
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<Result<ServerSettingsSummary>>(
                    new GetServerSettings(),
                    cancellationToken
                )
            ).Value.ToSettings()
        );

    /// <summary>Saves what each household may spend on models a month and what it may store, unless it has its own, and the ceiling on what every household together may spend. Each is in force on the next ask, with no restart. Each setting is checked first, then saved, and recorded only when it changed.</summary>
    /// <param name="request">The settings to keep.</param>
    /// <response code="204">The settings are kept.</response>
    /// <response code="400">The budget is not from $0 to $10,000 in whole cents, the ceiling is not from $0 to $10,000 in whole cents, or the storage quota is not from 1 MB to 1,048,576 MB.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpPut("settings", Name = "SetAdminSettings")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> SetSettings(
        AdminSettings request,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new SetServerSettings(
                User.GetAccountId(),
                request.ModelBudgetUsd,
                request.StorageQuotaMb,
                request.ModelCeilingUsd
            ),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Lists what instance admins did, newest first, 50 to a page.</summary>
    /// <param name="admin">Only the actions of this admin. Leave out for any.</param>
    /// <param name="target">Only the actions done to this target. Leave out for any. Given with <c>admin</c>, both must match.</param>
    /// <param name="page">The page, from 1. A page past the end is empty.</param>
    /// <response code="200">The page, and how many entries match in all.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("activity", Name = "ListAdminActions")]
    [ProducesResponseType<AdminActionList>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AdminActionList>> ListActions(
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
            ).Value.ToActionList()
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
            new GrantAdmin(User.GetAccountId(), id, await HttpContext.ReadSignedInAtAsync()),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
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
            new RevokeAdmin(User.GetAccountId(), id, await HttpContext.ReadSignedInAtAsync()),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Names the households that deleting the account would delete too, because it is their only member.</summary>
    /// <param name="id">The account's id.</param>
    /// <response code="200">The households' names, in order; none when no household would be deleted.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such account.</response>
    [HttpGet("accounts/{id:guid}/deletion", Name = "GetAccountDeletionPreview")]
    [ProducesResponseType<AccountDeletionPreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<AccountDeletionPreview>> PreviewAccountDeletion(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result<Domain.Admin.AccountDeletionPreview>>(
            new GetAccountDeletionPreview(id),
            cancellationToken
        );
        return result.IsSuccess
            ? Ok(new AccountDeletionPreview(result.Value.HouseholdNames))
            : ToRefusal(result);
    }

    /// <summary>Deletes an account, the caller's own included: its sign-ins, access tokens, OAuth connections and sessions go, and each household it was the only member of is suspended and deleted. What it made in other households stays. It cannot be undone. Needs a sign-in of the last 5 minutes. A caller deleting their own account is signed out.</summary>
    /// <param name="id">The account's id.</param>
    /// <param name="request">The account's email, to confirm.</param>
    /// <response code="204">The account is deleted.</response>
    /// <response code="400">The email is not the account's email.</response>
    /// <response code="403">The session's sign-in is older than 5 minutes or of unknown time: sign in again and repeat.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no such account.</response>
    /// <response code="409">The account is the only enabled admin.</response>
    [HttpPost("accounts/{id:guid}/deletion", Name = "DeleteAccountAsAdmin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult> DeleteAccount(
        Guid id,
        AccountDeletionRequest request,
        [FromServices] SignInManager<SessionAccount> signIn,
        CancellationToken cancellationToken
    )
    {
        var actor = User.GetAccountId();
        var result = await bus.InvokeAsync<Result>(
            new DeleteAccount(actor, id, request.Email, await HttpContext.ReadSignedInAtAsync()),
            cancellationToken
        );
        if (result.IsFailed)
            return ToRefusal(result);

        if (actor == id)
            await signIn.SignOutAsync();
        return NoContent();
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
            new DisableAccount(User.GetAccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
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
            new EnableAccount(User.GetAccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    /// <summary>Reads who may create an account on this server.</summary>
    /// <response code="200">The mode.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("sign-ups", Name = "GetSignUps")]
    [ProducesResponseType<SignUpSettings>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<SignUpSettings>> GetSignUps(
        CancellationToken cancellationToken
    ) =>
        Ok(
            new SignUpSettings(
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
    public async Task<ActionResult> SetSignUps(
        SignUpSettings request,
        CancellationToken cancellationToken
    )
    {
        await bus.InvokeAsync<Result>(
            new SetSignUpMode(User.GetAccountId(), request.Mode.ToDomain()),
            cancellationToken
        );
        return NoContent();
    }

    /// <summary>Lists the sign-up invites that can still be used, oldest first.</summary>
    /// <response code="200">The open invites, and whether this server can email a link.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpGet("sign-up-invites", Name = "ListSignUpInvites")]
    [ProducesResponseType<SignUpInviteList>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<SignUpInviteList>> ListSignUpInvites(
        CancellationToken cancellationToken
    ) =>
        Ok(
            (
                await bus.InvokeAsync<Result<IReadOnlyList<Domain.Admin.OpenSignUpInvite>>>(
                    new ListSignUpInvites(),
                    cancellationToken
                )
            ).Value.ToInviteList(canEmail: providers.PasswordReset)
        );

    /// <summary>Makes a sign-up invite: one person with its link can make an account and a household of their own, even when sign-ups are invite only. It works once, for 14 days, and is bound to an email when one is given. The token is in the answer once and is not kept.</summary>
    /// <param name="request">The email to bind it to, and whether to email the link.</param>
    /// <response code="201">The invite and its token. <c>emailed</c> is false when the email was not asked for or did not send.</response>
    /// <response code="400">The email is not an address, or the link is to be emailed and there is no email or this server sends no email.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in. The cases are the same response.</response>
    [HttpPost("sign-up-invites", Name = "MakeSignUpInvite")]
    [ProducesResponseType<CreatedSignUpInvite>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<CreatedSignUpInvite>> MakeSignUpInvite(
        NewSignUpInvite request,
        CancellationToken cancellationToken
    )
    {
        if (request.SendEmail && !providers.PasswordReset)
            return ToRefusal(Result.Fail(new SignUpInviteNotEmailable()));

        var made = await bus.InvokeAsync<Result<CreateSignUpInviteResult>>(
            new CreateSignUpInvite(
                User.GetAccountId(),
                request.Email,
                request.SendEmail,
                $"{PublicOrigin.From(configuration)}/register"
            ),
            cancellationToken
        );
        return made.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, made.Value.ToContract())
            : ToRefusal(made);
    }

    /// <summary>Withdraws a sign-up invite that has not been used. Nothing is asked first.</summary>
    /// <param name="id">The invite's id.</param>
    /// <response code="204">The invite no longer works.</response>
    /// <response code="404">The caller is not an instance admin, or nobody is signed in (the cases are the same response), or there is no open invite with that id.</response>
    [HttpDelete("sign-up-invites/{id:guid}", Name = "RevokeSignUpInvite")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> RevokeSignUpInvite(Guid id, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result>(
            new RevokeSignUpInvite(User.GetAccountId(), id),
            cancellationToken
        );
        return result.IsSuccess ? NoContent() : ToRefusal(result);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            EmailInvalid => StatusCode(
                Problems.EmailInvalid.Status,
                Problems.EmailInvalid.CreateProblemDetails(
                    "Enter an email address such as name@example.com."
                )
            ),
            SignUpInviteNotEmailable => StatusCode(
                Problems.SignUpInviteNotEmailable.Status,
                Problems.SignUpInviteNotEmailable.CreateProblemDetails(
                    "Give an email, and check that this server sends email."
                )
            ),
            NoSuchSignUpInvite => StatusCode(
                Problems.SignUpInviteNotFound.Status,
                Problems.SignUpInviteNotFound.CreateProblemDetails(
                    "There is no open sign-up invite with that id."
                )
            ),
            RecentSignInRequired => StatusCode(
                Problems.SignInAgain.Status,
                Problems.SignInAgain.CreateProblemDetails("Sign in again to continue.")
            ),
            HouseholdNotSuspended => StatusCode(
                Problems.HouseholdNotSuspended.Status,
                Problems.HouseholdNotSuspended.CreateProblemDetails("Suspend the household first.")
            ),
            HouseholdNameMismatch => StatusCode(
                Problems.HouseholdNameMismatch.Status,
                Problems.HouseholdNameMismatch.CreateProblemDetails(
                    "That is not the household's name."
                )
            ),
            AccountEmailMismatch => StatusCode(
                Problems.AccountEmailMismatch.Status,
                Problems.AccountEmailMismatch.CreateProblemDetails(
                    "That is not the account's email."
                )
            ),
            LastAdmin => StatusCode(
                Problems.LastAdmin.Status,
                Problems.LastAdmin.CreateProblemDetails("The server needs at least one admin.")
            ),
            CannotDisableOwnAccount => StatusCode(
                Problems.DisableOwnAccount.Status,
                Problems.DisableOwnAccount.CreateProblemDetails(
                    "You can't disable your own account."
                )
            ),
            BudgetInvalid => StatusCode(
                Problems.BudgetInvalid.Status,
                Problems.BudgetInvalid.CreateProblemDetails(
                    "A budget is from $0 to $10,000, in whole cents."
                )
            ),
            StorageQuotaInvalid => StatusCode(
                Problems.StorageQuotaInvalid.Status,
                Problems.StorageQuotaInvalid.CreateProblemDetails(
                    "A storage quota is from 1 MB to 1,048,576 MB, in whole megabytes, or no limit."
                )
            ),
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.CreateProblemDetails("There is no household with that id.")
            ),
            NoSuchAccount => StatusCode(
                Problems.NoSuchAccount.Status,
                Problems.NoSuchAccount.CreateProblemDetails("There is no account with that id.")
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
