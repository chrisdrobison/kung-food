namespace KungFood.PlannerModelEvaluation;

/// <summary>
/// One invented wish. <paramref name="Expected"/> are the preferences the instructions say it gives; <paramref name="RefusalCheck"/> marks
/// a case with a part that must give no preference; <paramref name="Gap"/> says what the vocabulary cannot say, for a case that shows it.
/// </summary>
public sealed record WishCase(
    string Id,
    string Category,
    string Text,
    IReadOnlyList<string> Tags,
    IReadOnlyList<PlanDay> Days,
    IReadOnlyList<Preference> Expected,
    int ExpectedNotUnderstood,
    bool RefusalCheck,
    string? Gap
);
