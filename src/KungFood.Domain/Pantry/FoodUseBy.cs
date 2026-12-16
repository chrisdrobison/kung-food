namespace KungFood.Domain.Pantry;

/// <summary>
/// The dates of a food that is have or low somewhere. <paramref name="Soonest"/> is its soonest use-by date from today on, or null.
/// <paramref name="LastDay"/> is the last day it is on hand: its latest date, or null when a stock of it has no date.
/// </summary>
public sealed record FoodUseBy(DateOnly? Soonest, DateOnly? LastDay);
