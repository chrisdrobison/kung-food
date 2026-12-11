using KungFood.Domain.Households;

namespace KungFood.Application.Planning;

/// <summary>
/// Adds each pick as a recipe meal at the end of its day of the week that starts on <paramref name="Monday"/>, at scale 1 for every
/// eater with no note, in one change: all or none. The picks need not have come from a proposal.
/// </summary>
public sealed record AcceptWeekProposal(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<ProposalPick> Picks
) : IHouseholdScoped;
