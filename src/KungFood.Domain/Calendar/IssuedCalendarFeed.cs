namespace KungFood.Domain.Calendar;

/// <summary>A feed with the secret of its address, which is shown once and cannot be read again.</summary>
public sealed record IssuedCalendarFeed(CalendarFeed Feed, string Secret);
