namespace KungFood.Application.Planning;

/// <summary>The most minutes a recipe may take on <paramref name="Day"/>.</summary>
public sealed record PlanDayBudget(DateOnly Day, int Minutes);
