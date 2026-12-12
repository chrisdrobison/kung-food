using KungFood.Domain.Households;
using KungFood.Domain.Planning;

namespace KungFood.Application.Planning;

/// <summary>
/// Adds each pick as a recipe meal at the end of its day of the week that starts on <paramref name="Monday"/>, with the scale,
/// eaters and note it names (scale 1, every eater, no note when it names none), in one change: all or none. The picks need not have
/// come from a proposal. More than <paramref name="MaxPicks"/> picks are refused.
/// </summary>
public sealed record AcceptWeekProposal(
    Caller Caller,
    DateOnly Monday,
    IReadOnlyList<ProposalPick> Picks,
    int MaxPicks = WeekProposer.MaxPicks
) : IHouseholdScoped;
