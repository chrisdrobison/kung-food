namespace KungFood.PlannerModelEvaluation;

public sealed record WishCaseData(
    string Id,
    string Category,
    string Text,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<PlanDay>? Days = null,
    IReadOnlyList<string>? Expected = null,
    int NotUnderstood = 0,
    string? Gap = null,
    int FillerBefore = 0,
    int FillerAfter = 0
);
