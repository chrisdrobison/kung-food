using KungFood.Contracts;

namespace KungFood.SampleData.Model;

public sealed record CookLogData(
    string Recipe,
    int DaysAgo,
    string? Note,
    Dictionary<string, CookLogVerdictKind>? Verdicts
);
