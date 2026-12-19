namespace KungFood.Domain.Planning;

/// <summary>A food on hand: <paramref name="Low"/> when no location has it as have, <paramref name="UseBy"/> the soonest date from today on, if any.</summary>
public sealed record PlanningFood(string FoodId, string Name, bool Low, DateOnly? UseBy);
