namespace KungFood.Domain.CookLog;

/// <summary>An eater's newest verdict on a recipe as a list shows it, under the name the eater has now.</summary>
public sealed record ListedVerdict(
    Guid EaterId,
    string EaterName,
    Verdict Verdict,
    DateOnly CookedOn
);
