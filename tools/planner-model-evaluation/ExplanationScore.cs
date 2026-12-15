namespace KungFood.PlannerModelEvaluation;

public sealed record ExplanationScore(
    bool SchemaValid,
    bool DaysOk,
    IReadOnlyList<PlanDay> MissingDays,
    IReadOnlyList<PlanDay> ExtraDays,
    IReadOnlyList<LineScore> Lines
)
{
    public bool AllClean => SchemaValid && DaysOk && Lines.All(l => l.Clean);
}
