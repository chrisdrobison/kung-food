namespace KungFood.PlannerModelEvaluation;

public sealed record DayLink(PlanDay Day, IReadOnlyList<string> SharedFreshFoods);
