namespace KungFood.PlannerModelEvaluation;

/// <summary>What the solver used for one picked day. These are the only facts a line may be written from.</summary>
public sealed record DayFacts(
    PlanDay Day,
    string Title,
    int? TotalMinutes,
    IReadOnlyList<string> ProteinGroups,
    IReadOnlyList<string> FreshFoods,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<DayLink> Links
);
