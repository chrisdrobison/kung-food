namespace KungFood.PlannerModelEvaluation;

/// <summary>One flat shape for the union: the kind names which of the other fields are used and the rest are null.</summary>
public sealed record Preference(
    PreferenceKind Kind,
    string? Tag,
    int? Min,
    int? Max,
    WishGroup? Group,
    PlanDay? Day,
    int? Minutes,
    string? Food
);
