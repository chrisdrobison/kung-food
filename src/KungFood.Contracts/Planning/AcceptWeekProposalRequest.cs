namespace KungFood.Contracts;

/// <summary>The recipes to add to a week.</summary>
/// <param name="Picks">One to 100 picks, each a different recipe. Each becomes a recipe meal at the end of its day.</param>
public sealed record AcceptWeekProposalRequest(IReadOnlyList<ProposalPickRequest> Picks);
