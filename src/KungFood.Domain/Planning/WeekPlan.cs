namespace KungFood.Domain.Planning;

/// <summary>
/// A household's plan for one week, named by its <paramref name="Monday"/>. <paramref name="Meals"/> are by day, then position.
/// <paramref name="AddedToShoppingAt"/> is when the week was last put on the shopping list, null when it never was.
/// </summary>
public sealed record WeekPlan(
    DateOnly Monday,
    IReadOnlyList<PlannedMeal> Meals,
    DateTimeOffset? AddedToShoppingAt = null
);
