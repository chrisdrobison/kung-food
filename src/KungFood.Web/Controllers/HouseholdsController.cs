using System.Security.Claims;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Contracts;
using KungFood.Domain.Households;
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
    [ProducesResponseType<IReadOnlyList<HouseholdSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    public async Task<ActionResult<IReadOnlyList<HouseholdSummary>>> List(CancellationToken cancellationToken)
    {
        if (SignedInAccount() is not { } accountId)
            return Unauthorized();

        var listed = await bus.InvokeAsync<Result<IReadOnlyList<Household>>>(new ListHouseholds(accountId), cancellationToken);
        return listed.IsSuccess
            ? Ok((IReadOnlyList<HouseholdSummary>)[.. listed.Value.Select(h => h.ToSummary(accountId))])
            : Refused(listed);
    }

    /// <summary>Reads one household the signed-in account is a member of.</summary>
    /// <param name="householdId">The household's id.</param>
    /// <response code="200">The household and its members.</response>
    /// <response code="401">Nobody is signed in.</response>
    /// <response code="404">There is no such household, or the signed-in account is not a member of it.</response>
    [HttpGet("{householdId:guid}", Name = "GetHousehold")]
    [ProducesResponseType<HouseholdSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, Problems.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, Problems.ContentType)]
    public async Task<ActionResult<HouseholdSummary>> Get(Guid householdId, CancellationToken cancellationToken)
    {
        if (SignedInAccount() is not { } accountId)
            return Unauthorized();

        var caller = await bus.InvokeAsync<Result<Caller>>(new ResolveCaller(accountId, householdId), cancellationToken);
        if (caller.IsFailed)
            return Refused(caller);

        var read = await bus.InvokeAsync<Result<Household>>(new GetHousehold(caller.Value), cancellationToken);
        return read.IsSuccess ? Ok(read.Value.ToSummary(accountId)) : Refused(read);
    }

    private Guid? SignedInAccount() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private ActionResult Refused(ResultBase result) =>
        result.Errors[0] switch
        {
            NoSuchHousehold => StatusCode(
                Problems.NoSuchHousehold.Status,
                Problems.NoSuchHousehold.Refusing("There is no household with that id that you belong to.")),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
}
