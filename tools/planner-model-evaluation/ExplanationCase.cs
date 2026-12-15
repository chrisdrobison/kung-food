namespace KungFood.PlannerModelEvaluation;

public sealed record ExplanationCase(string Id, string Description, IReadOnlyList<DayFacts> Days);
