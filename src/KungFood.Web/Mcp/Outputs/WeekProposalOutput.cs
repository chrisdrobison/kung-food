namespace KungFood.Web.Mcp.Outputs;

/// <param name="Week">The week's Monday, <c>yyyy-MM-dd</c>.</param>
/// <param name="Days">The days proposed for, in date order; empty when the week has no empty day from today on.</param>
/// <param name="LeftOut">How many recipes were kept from every day asked for because an eater of that day does not eat a food in them.</param>
/// <param name="Preferences">One entry for each preference asked for, in order, with whether the week meets it; empty when none was.</param>
/// <param name="Limits">Says what the food check covers; present whenever recipes were left out or anyone keeps a food.</param>
internal sealed record WeekProposalOutput(
    string Week,
    IReadOnlyList<ProposedDayOutput> Days,
    int LeftOut,
    IReadOnlyList<PreferenceOutput> Preferences,
    string? Limits
);
