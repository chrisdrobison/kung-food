namespace KungFood.Domain.Planning;

/// <summary>Whether the proposed week meets a preference; <paramref name="Found"/> is the meals of the kind, for a nights preference.</summary>
public sealed record PreferenceOutcome(WeekPreference Preference, bool Met, int? Found = null);
