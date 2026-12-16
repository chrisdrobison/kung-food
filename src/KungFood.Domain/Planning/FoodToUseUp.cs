namespace KungFood.Domain.Planning;

/// <summary>A catalogue food whose soonest use-by date falls in the week, and the day it has to be used by.</summary>
public sealed record FoodToUseUp(string FoodId, DateOnly Date);
