namespace KungFood.Domain.Planning;

/// <summary>What is proposed for the days asked for, in date order. It is never stored.</summary>
/// <param name="LeftOut">How many recipes were kept from every night by a food an eater of that night does not eat.</param>
/// <param name="Preferences">Whether the week meets each preference, in the order asked.</param>
public sealed record WeekProposal(
    IReadOnlyList<ProposedDay> Days,
    int LeftOut = 0,
    IReadOnlyList<PreferenceOutcome>? Preferences = null
);
