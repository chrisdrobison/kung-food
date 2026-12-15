namespace KungFood.Contracts;

/// <summary>What a member's wishes came to. Nothing is kept: the member sees it, and sends what they accept with the proposal request.</summary>
/// <param name="Preferences">The wishes that were understood, in the shape a proposal request takes: send them back as `preferences`. `met` is false and `found` is left out, as nothing was proposed yet.</param>
/// <param name="NightLimits">Time limits for nights, each to be sent as that night's `budgetMinutes`.</param>
/// <param name="NotUnderstood">Parts of the text that could not be placed, in the member's own words.</param>
/// <param name="Conflicts">Wishes in `preferences` that cannot all be met.</param>
public sealed record WeekWishesDetail(
    IReadOnlyList<ProposalPreferenceDetail> Preferences,
    IReadOnlyList<WishNightLimitDetail> NightLimits,
    IReadOnlyList<string> NotUnderstood,
    IReadOnlyList<WishConflictDetail> Conflicts
);
