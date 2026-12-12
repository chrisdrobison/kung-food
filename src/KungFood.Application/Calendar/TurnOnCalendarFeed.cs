using KungFood.Domain.Households;

namespace KungFood.Application.Calendar;

/// <summary>Turns the household's calendar feed on. The answer carries the secret of its address, once.</summary>
public sealed record TurnOnCalendarFeed(Caller Caller) : IHouseholdScoped;
