namespace KungFood.Domain.Planning;

/// <summary>What is proposed for the days asked for, in date order. It is never stored.</summary>
public sealed record WeekProposal(IReadOnlyList<ProposedDay> Days);
