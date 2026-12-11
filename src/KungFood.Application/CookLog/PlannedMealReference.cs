namespace KungFood.Application.CookLog;

/// <summary>The planned meal a cook log entry answers: the week's Monday and the meal's id in it.</summary>
public sealed record PlannedMealReference(DateOnly Week, Guid MealId);
