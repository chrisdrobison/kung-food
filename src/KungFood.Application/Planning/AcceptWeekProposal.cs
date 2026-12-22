using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>
/// Adds each pick as a meal at the end of its day of the week, all or none. The picks need not have come from a proposal.
/// </summary>
public sealed record AcceptWeekProposal(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<ProposalPick> Picks,
    int MaxPicks = WeekProposer.MaxPicks
) : IHouseholdScoped;
