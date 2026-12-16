namespace KungFood.Domain.Pantry;

/// <summary>A food of a recipe that is due soon in the pantry: its name and its soonest use-by date from today on.</summary>
public sealed record FoodDueSoon(string Name, DateOnly UseBy);
