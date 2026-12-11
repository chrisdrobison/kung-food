namespace KungFood.Domain.Planning;

/// <summary>
/// What is proposed for the days asked for, in date order. <paramref name="LeftOut"/> is how many recipes that could have been proposed
/// were left out because an eater does not eat a food in them. It is never stored.
/// </summary>
public sealed record WeekProposal(IReadOnlyList<ProposedDay> Days, int LeftOut = 0);
