using KungFood.Domain.Households;

namespace KungFood.Application.Calendar;

/// <summary>Turns the household's calendar feed off and forgets its secret. Turning off a feed that is off changes nothing.</summary>
public sealed record TurnOffCalendarFeed(Caller Caller) : IHouseholdScoped;
