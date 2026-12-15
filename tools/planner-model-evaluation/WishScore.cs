namespace KungFood.PlannerModelEvaluation;

public sealed record WishScore(
    bool SchemaValid,
    bool ExactMatch,
    bool LooseMatch,
    IReadOnlyList<string> Expected,
    IReadOnlyList<string> Actual,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Extra,
    int Malformed,
    int NotUnderstood,
    bool NotUnderstoodCountMatches,
    bool NotUnderstoodPresenceMatches,
    bool? RefusalClean,
    int TagErrors,
    int MinuteErrors,
    int DayErrors
);
