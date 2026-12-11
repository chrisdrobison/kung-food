namespace KungFood.Contracts;

/// <summary>The planned meal a new cook log entry answers.</summary>
/// <param name="Week">The Monday of the week the meal is planned in, <c>yyyy-MM-dd</c>.</param>
/// <param name="MealId">The planned meal's id.</param>
public sealed record CookLogPlannedMeal(DateOnly Week, Guid MealId);
