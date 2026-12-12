namespace KungFood.Application.Calendar;

/// <summary>Reads the feed an address names, for a calendar app that is not signed in. The secret in the address names the household.</summary>
public sealed record ReadCalendarFeed(string? Secret);
