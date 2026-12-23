namespace KungFood.Domain.CookLog;

/// <summary>What a recipe's cook log comes to: when it was last cooked, how many times, and each eater's latest verdict by name, and the newest note.</summary>
public sealed record CookLogSummary(
    DateOnly LastCookedOn,
    int TimesCooked,
    IReadOnlyList<LatestVerdict> Verdicts,
    LastCookNote? LastNote = null
);
