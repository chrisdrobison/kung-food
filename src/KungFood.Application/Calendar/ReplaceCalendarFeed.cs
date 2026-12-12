using KungFood.Domain.Households;

namespace KungFood.Application.Calendar;

/// <summary>Gives the household's calendar feed a new secret, so the old address stops working at once. The answer carries the new one, once.</summary>
public sealed record ReplaceCalendarFeed(Caller Caller) : IHouseholdScoped;
