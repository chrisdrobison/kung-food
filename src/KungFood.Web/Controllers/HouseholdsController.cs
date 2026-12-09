using FluentResults;
using KungFood.Application.Households;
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

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.Refusing(Problems.NoSuchHouseholdDetail)
            ),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
