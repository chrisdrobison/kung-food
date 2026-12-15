namespace KungFood.Domain.Planning;

/// <summary>
/// What is proposed for the days asked for, in date order. <paramref name="LeftOut"/> is how many recipes that could have been proposed
/// were kept from every night asked for by a food an eater of that night does not eat. A recipe kept from only some nights is not
/// counted. <paramref name="Preferences"/> say, for each preference asked for in its order, whether the week meets it. It is never stored.
/// </summary>
public sealed record WeekProposal(
    IReadOnlyList<ProposedDay> Days,
    int LeftOut = 0,
    IReadOnlyList<PreferenceOutcome>? Preferences = null
);
