namespace KungFood.PlannerModelEvaluation;

public sealed record WeekWishes(
    IReadOnlyList<Preference> Preferences,
    IReadOnlyList<string> NotUnderstood
);
