namespace KungFood.Contracts;

/// <summary>A food of a recipe that is due soon in the pantry.</summary>
/// <param name="Name">The food's name.</param>
/// <param name="UseBy">The soonest use-by date of the food from today on.</param>
public sealed record FoodDueSoonDetail(string Name, DateOnly UseBy);
