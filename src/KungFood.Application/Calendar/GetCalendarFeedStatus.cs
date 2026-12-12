using KungFood.Domain.Households;

namespace KungFood.Application.Calendar;

/// <summary>Asks whether the caller's household has its calendar feed on, and since when. The answer never holds the secret.</summary>
public sealed record GetCalendarFeedStatus(Caller Caller) : IHouseholdScoped;
