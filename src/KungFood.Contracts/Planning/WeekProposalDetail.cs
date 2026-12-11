namespace KungFood.Contracts;

/// <summary>The meals proposed for the days asked for, in date order. Nothing of it is stored.</summary>
/// <param name="Days">One entry for each day asked for.</param>
public sealed record WeekProposalDetail(IReadOnlyList<ProposedDayDetail> Days);
