using FluentResults;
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
    [ProducesResponseType<IReadOnlyList<HouseholdSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<HouseholdSummary>>> List(
        CancellationToken cancellationToken
    )
    {
        var accountId = User.AccountId();
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(accountId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok(
                (IReadOnlyList<HouseholdSummary>)
                    [.. listed.Value.Select(h => h.ToSummary(accountId))]
            )
            : Refused(listed);
    }

    /// <summary>Lists the households the signed-in account is a member of, first starting an empty one it owns when it has none, as after the only household it had was deleted. Two at once start one.</summary>
    /// <response code="200">The households, with their members. At least one.</response>
    /// <response code="401">Nobody is signed in.</response>
    [HttpPost(Name = "StartHouseholdIfNone")]
    [Authorize(Policy = SignedInPolicy.Name)]
    [ProducesResponseType<IReadOnlyList<HouseholdSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<HouseholdSummary>>> StartIfNone(
        CancellationToken cancellationToken
    )
    {
        var accountId = User.AccountId();
        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Household>>>(
            new StartHouseholdIfNone(accountId),
            cancellationToken
        );
        return listed.IsSuccess
            ? Ok(
                (IReadOnlyList<HouseholdSummary>)
                    [.. listed.Value.Select(h => h.ToSummary(accountId))]
            )
            : Refused(listed);
    }

    /// <summary>Reads one household the signed-in account is a member of.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The household and its members.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("{householdId:guid}", Name = "GetHousehold")]
    [Authorize(Policy = HouseholdMemberPolicy.Name)]
    [ProducesResponseType<HouseholdSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdSummary>> Get(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.Caller();
        var read = await bus.InvokeAsync<Result<Household>>(
            new GetHousehold(caller),
            cancellationToken
        );
        return read.IsSuccess ? Ok(read.Value.ToSummary(caller.AccountId)) : Refused(read);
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
    [ProducesResponseType<HouseholdSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdSummary>> Rename(
        Guid householdId,
        HouseholdChanges request,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.Caller();
        var renamed = await bus.InvokeAsync<Result<Household>>(
            new RenameHousehold(caller, request.Name ?? ""),
            cancellationToken
        );
        return renamed.IsSuccess ? Ok(renamed.Value.ToSummary(caller.AccountId)) : Refused(renamed);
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
    [ProducesResponseType<HouseholdSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdSummary>> MakeOwner(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.Caller();
        var made = await bus.InvokeAsync<Result<Household>>(
            new MakeOwner(caller, accountId),
            cancellationToken
        );
        return made.IsSuccess ? Ok(made.Value.ToSummary(caller.AccountId)) : Refused(made);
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
    [ProducesResponseType<HouseholdSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, Problems.ContentType)]
    public async Task<ActionResult<HouseholdSummary>> StepDown(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        var caller = HttpContext.Caller();
        var stepped = await bus.InvokeAsync<Result<Household>>(
            new StepDown(caller),
            cancellationToken
        );
        return stepped.IsSuccess ? Ok(stepped.Value.ToSummary(caller.AccountId)) : Refused(stepped);
    }

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            HouseholdNameMissing => StatusCode(
                Problems.HouseholdNameMissing.Status,
                Problems.HouseholdNameMissing.Refusing("A household needs a name.")
            ),
            HouseholdNameTooLong refusal => StatusCode(
                Problems.HouseholdNameTooLong.Status,
                Problems.HouseholdNameTooLong.Refusing(
                    $"A household's name is at most {refusal.Limit} characters."
                )
            ),
            NotAnOwner => StatusCode(
                Problems.OwnerOnly.Status,
                Problems.OwnerOnly.Refusing(
                    "Only an owner of the household may rename it or change who is an owner."
                )
            ),
            LastOwner => StatusCode(
                Problems.LastOwner.Status,
                Problems.LastOwner.Refusing(
                    "A household needs an owner. Make another member an owner first."
                )
            ),
            NoSuchMember => StatusCode(
                Problems.NoSuchMember.Status,
                Problems.NoSuchMember.Refusing("That account is not a member of the household.")
            ),
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.Refusing(Problems.NoSuchHouseholdDetail)
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
