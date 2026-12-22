namespace KungFood.Contracts;

/// <summary>When a recipe is next planned.</summary>
/// <param name="On">The first day on or after the given date on which any week plan of the household has the recipe, <c>yyyy-MM-dd</c>. Null when there is none.</param>
public sealed record NextPlannedDayDetail(DateOnly? On);
