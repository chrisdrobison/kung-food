namespace KungFood.PlannerModelEvaluation;

public sealed record ExplanationResult(
    ExplanationCase Case,
    CallRecord Call,
    ExplanationScore Score,
    WeekExplanations? Answer
);
