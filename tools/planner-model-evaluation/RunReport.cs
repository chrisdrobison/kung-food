namespace KungFood.PlannerModelEvaluation;

public sealed record RunReport(
    string ModelConfig,
    bool DryRun,
    DateTimeOffset StartedAt,
    IReadOnlyList<WishResult> Wishes,
    IReadOnlyList<ExplanationResult> Explanations
);
