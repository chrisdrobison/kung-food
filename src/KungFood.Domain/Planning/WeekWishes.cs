namespace KungFood.Domain.Planning;

/// <summary>
/// What a member's wishes came to after the guards: the preferences and night limits to offer, the parts that were not understood in the
/// member's own words, and the wishes that disagree. A proposal for the member to accept; nothing is kept.
/// </summary>
public sealed record WeekWishes(
    IReadOnlyList<WeekPreference> Preferences,
    IReadOnlyList<WishNightLimit> NightLimits,
    IReadOnlyList<string> NotUnderstood,
    IReadOnlyList<WishContradiction> Contradictions
);
