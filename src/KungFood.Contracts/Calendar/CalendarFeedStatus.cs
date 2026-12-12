namespace KungFood.Contracts;

/// <summary>Whether the household's calendar feed is on. It never carries the secret of the address.</summary>
/// <param name="On">Whether the feed is on. When it is off, it has no address.</param>
/// <param name="TurnedOnAt">When the feed was first turned on; null when it is off. Making a new address does not change it.</param>
public sealed record CalendarFeedStatus(bool On, DateTimeOffset? TurnedOnAt);
