namespace KungFood.Domain.Calendar;

/// <summary>
/// A household's calendar feed while it is on. The secret in its address is never part of it; only a hash of it is kept.
/// <paramref name="TurnedOnAt"/> is when the feed was first turned on, and does not change when its address is replaced.
/// </summary>
public sealed record CalendarFeed(Guid HouseholdId, DateTimeOffset TurnedOnAt);
