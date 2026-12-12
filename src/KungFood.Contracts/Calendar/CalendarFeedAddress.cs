namespace KungFood.Contracts;

/// <summary>The address of a calendar feed, shown once, when it is turned on or replaced. It cannot be read again.</summary>
/// <param name="Secret">The secret of the address, 43 URL-safe characters. Whoever holds it can read the household's meal plan.</param>
/// <param name="Path">The path to subscribe to on this server, <c>/api/calendar/{secret}.ics</c>.</param>
/// <param name="TurnedOnAt">When the feed was first turned on.</param>
public sealed record CalendarFeedAddress(string Secret, string Path, DateTimeOffset TurnedOnAt);
