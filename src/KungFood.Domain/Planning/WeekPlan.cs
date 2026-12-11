namespace KungFood.Domain.Planning;

/// <summary>A household's plan for one week, named by its <paramref name="Monday"/>. <paramref name="Meals"/> are by day, then position.</summary>
public sealed record WeekPlan(DateOnly Monday, IReadOnlyList<PlannedMeal> Meals);
