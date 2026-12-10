namespace KungFood.Domain.CookLog;

/// <summary>An eater's newest verdict on a recipe, and the date it was cooked on.</summary>
public sealed record LatestVerdict(
    Guid EaterId,
    string EaterName,
    Verdict Verdict,
    DateOnly CookedOn,
    string? Note
);
