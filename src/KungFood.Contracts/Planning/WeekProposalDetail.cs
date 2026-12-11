namespace KungFood.Contracts;

/// <summary>The meals proposed for the days asked for, in date order. Nothing of it is stored.</summary>
/// <param name="Days">One entry for each day asked for.</param>
/// <param name="LeftOut">How many recipes that could have been proposed were left out because an eater of the household does not eat a food the catalogue found in them. Recipes already planned that week or named in `without` are not counted. Kept to the foods the catalogue recognises, so it is no promise about the rest.</param>
public sealed record WeekProposalDetail(IReadOnlyList<ProposedDayDetail> Days, int LeftOut);
