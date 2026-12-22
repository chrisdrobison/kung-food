using FluentResults;

namespace KungFood.Application.Calendar;

/// <summary>Refuses a feed secret that is unknown, replaced, turned off or malformed.</summary>
public sealed class NoSuchCalendarFeed() : Error("no calendar feed has that address");
