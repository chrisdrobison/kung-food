namespace KungFood.Contracts;

/// <summary>The meals proposed for the days asked for, in date order. Nothing of it is stored.</summary>
/// <param name="Days">One entry for each day asked for.</param>
/// <param name="LeftOut">How many recipes that could have been proposed were left out from every day asked for because an eater of that day does not eat a food the catalogue found in them. A recipe kept from only some days is not counted, and nor are recipes already planned that week or named in `without`. Kept to the foods the catalogue recognises, so it is no promise about the rest.</param>
/// <param name="Preferences">One entry for each preference asked for, in the order asked; empty when none was.</param>
public sealed record WeekProposalDetail(
    IReadOnlyList<ProposedDayDetail> Days,
    int LeftOut,
    IReadOnlyList<ProposalPreferenceDetail> Preferences
);
