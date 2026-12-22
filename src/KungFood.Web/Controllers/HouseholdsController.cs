using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace KungFood.Web.Controllers;

/// <summary>Reads the households the signed-in account belongs to.</summary>
[ApiController]
[Route("/api/households")]
public sealed class HouseholdsController(IMessageBus bus) : ControllerBase
{
    /// <summary>Lists the households the signed-in account is a member of.</summary>
    /// <response code="200">The households, with their members. A new account has one, which it owns.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpGet(Name = "ListHouseholds")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<IReadOnlyList<HouseholdDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<HouseholdDetail>>> List(
        CancellationToken cancellationToken
    )
    {
        var accountId = User.GetAccountId();
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(accountId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok(
                (IReadOnlyList<HouseholdDetail>)
                    [.. listed.Value.Select(h => h.ToSummary(accountId))]
            )
            : ToRefusal(listed);
    }

    /// <summary>Lists the households the signed-in account is a member of, first starting an empty one it owns when it has none, as after the only household it had was deleted. Two at once start one.</summary>
    /// <response code="200">The households, with their members. At least one.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpPost(Name = "StartHouseholdIfNone")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<IReadOnlyList<HouseholdDetail>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<HouseholdDetail>>> StartIfNone(
        CancellationToken cancellationToken
    )
    {
        var accountId = User.GetAccountId();
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Household>>>(
            new StartHouseholdIfNone(accountId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok(
                (IReadOnlyList<HouseholdDetail>)
                    [.. listed.Value.Select(h => h.ToSummary(accountId))]
            )
            : ToRefusal(listed);
    }

    /// <summary>Reads one household the signed-in account is a member of.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The household and its members.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("{householdId:guid}", Name = "GetHousehold")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType<HouseholdDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdDetail>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.GetCaller();
        var read = await bus.InvokeAsync<Result<Household>>(
            new GetHousehold(caller),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToSummary(caller.AccountId)) : ToRefusal(read);
    }

    /// <summary>Renames the household. Only an owner may.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">What the household becomes.</param>
    /// <response code="200">The household as renamed.</response>
    /// <response code="400">The name is empty or too long, or the request header is missing.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPut("{householdId:guid}", Name = "RenameHousehold")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType<HouseholdDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdDetail>> Rename(
        Guid householdId,
        HouseholdChanges request,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.GetCaller();
        var renamed = await bus.InvokeAsync<Result<Household>>(
            new RenameHousehold(caller, request.Name ?? ""),
            cancellationToken
        );
        return renamed.IsSuccess
            ? Ok(renamed.Value.ToSummary(caller.AccountId))
            : ToRefusal(renamed);
    }

    /// <summary>Makes a member an owner of the household. Only an owner may. Making an owner an owner changes nothing.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="accountId">The member's account id.</param>
    /// <response code="200">The household with its members' roles as changed.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, the signed-in account is not a member of it, or the account to make an owner is not.</response>
    [HttpPut("{householdId:guid}/owners/{accountId:guid}", Name = "MakeOwner")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType<HouseholdDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdDetail>> MakeOwner(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.GetCaller();
        var made = await bus.InvokeAsync<Result<Household>>(
            new MakeOwner(caller, accountId),
            cancellationToken
        );
        return made.IsSuccess ? Ok(made.Value.ToSummary(caller.AccountId)) : ToRefusal(made);
    }

    /// <summary>The signed-in owner becomes a member, unless they are the last owner.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The household with its members' roles as changed.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    /// <response code="409">The signed-in account is the last owner.</response>
    [HttpDelete("{householdId:guid}/owners/me", Name = "StepDown")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType<HouseholdDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<HouseholdDetail>> StepDown(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.GetCaller();
        var stepped = await bus.InvokeAsync<Result<Household>>(
            new StepDownAsOwner(caller),
            cancellationToken
        );
        return stepped.IsSuccess
            ? Ok(stepped.Value.ToSummary(caller.AccountId))
            : ToRefusal(stepped);
    }

    /// <summary>Lists the notices of households an owner deleted that the signed-in account belonged to and has not dismissed, newest first.</summary>
    /// <response code="200">The notices.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpGet("deletion-notices", Name = "ListHouseholdDeletionNotices")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<IReadOnlyList<Contracts.HouseholdDeletionNotice>>(
        StatusCodes.Status200OK
    )]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<
        ActionResult<IReadOnlyList<Contracts.HouseholdDeletionNotice>>
    > ListDeletionNotices(CancellationToken cancellationToken)
    {
        var listed = await bus.InvokeAsync<
            Result<IReadOnlyList<Domain.Households.HouseholdDeletionNotice>>
        >(new ListHouseholdDeletionNotices(User.GetAccountId()), cancellationToken);
        return listed.IsSuccess
            ? Ok(
                (IReadOnlyList<Contracts.HouseholdDeletionNotice>)
                    [.. listed.Value.Select(n => n.ToContract())]
            )
            : ToRefusal(listed);
    }

    /// <summary>Removes one of the signed-in account's own deletion notices. Another account's notice, or none, is left as it is.</summary>
    /// <param name="id">The notice's id.</param>
    /// <response code="204">The notice is gone, or was not the account's to remove.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpDelete("deletion-notices/{id:guid}", Name = "DismissHouseholdDeletionNotice")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult> DismissDeletionNotice(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var dismissed = await bus.InvokeAsync<Result>(
            new DismissHouseholdDeletionNotice(User.GetAccountId(), id),
            cancellationToken
        );
        return dismissed.IsSuccess ? NoContent() : ToRefusal(dismissed);
    }

    /// <summary>Says what deleting the household would delete. Only an owner may ask.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The household's name and what it holds.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("{householdId:guid}/deletion", Name = "GetHouseholdDeletionPreview")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType<Contracts.HouseholdDeletionPreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<Contracts.HouseholdDeletionPreview>> PreviewDeletion(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var read = await bus.InvokeAsync<Result<Domain.Households.HouseholdDeletionPreview>>(
            new GetHouseholdDeletionPreview(HttpContext.GetCaller()),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToContract()) : ToRefusal(read);
    }

    /// <summary>Deletes the household and everything in it: its recipes, photos, files, cookbooks, plans, lists and pantry. Only an owner may. Its members keep their accounts, are told on their next visit, and copies other households saved stay. It cannot be undone. The household is marked as being deleted and a background job does the work; asking again for one being deleted starts the job again. Needs a sign-in of the last 5 minutes.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <param name="request">The household's name, to confirm.</param>
    /// <response code="202">The household is being deleted.</response>
    /// <response code="400">The name is not the household's name.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="403">The session's sign-in is older than 5 minutes or of unknown time (sign in again and repeat), or the signed-in account is a member but not an owner.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpPost("{householdId:guid}/deletion", Name = "DeleteOwnHousehold")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult> DeleteOwn(
        Guid householdId,
        HouseholdDeletionRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await bus.InvokeAsync<Result>(
            new DeleteOwnHousehold(
                HttpContext.GetCaller(),
                request.Name,
                await HttpContext.ReadSignedInAtAsync()
            ),
            cancellationToken
        );
        return result.IsSuccess ? Accepted() : ToRefusal(result);
    }

    private ActionResult ToRefusal(ResultBase result) =>
        result.Errors[0] switch
        {
            HouseholdNameMissing => StatusCode(
                Problems.HouseholdNameMissing.Status,
                Problems.HouseholdNameMissing.CreateProblemDetails("A household needs a name.")
            ),
            HouseholdNameTooLong refusal => StatusCode(
                Problems.HouseholdNameTooLong.Status,
                Problems.HouseholdNameTooLong.CreateProblemDetails(
                    $"A household's name is at most {refusal.Limit} characters."
                )
            ),
            NotAnOwner => StatusCode(
                Problems.OwnerOnly.Status,
                Problems.OwnerOnly.CreateProblemDetails(
                    "Only an owner of the household may rename it, change who is an owner or delete it."
                )
            ),
            RecentSignInRequired => StatusCode(
                Problems.SignInAgain.Status,
                Problems.SignInAgain.CreateProblemDetails("Sign in again to continue.")
            ),
            HouseholdNameMismatch => StatusCode(
                Problems.HouseholdNameMismatch.Status,
                Problems.HouseholdNameMismatch.CreateProblemDetails(
                    "That is not the household's name."
                )
            ),
            LastOwner => StatusCode(
                Problems.LastOwner.Status,
                Problems.LastOwner.CreateProblemDetails(
                    "A household needs an owner. Make another member an owner first."
                )
            ),
            NoSuchMember => StatusCode(
                Problems.NoSuchMember.Status,
                Problems.NoSuchMember.CreateProblemDetails(
                    "That account is not a member of the household."
                )
            ),
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.CreateProblemDetails(Problems.NoSuchHouseholdDetail)
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
