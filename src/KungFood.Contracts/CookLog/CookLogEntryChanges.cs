namespace KungFood.Contracts;

/// <summary>What a cook log entry becomes. Who recorded it and when stay as they were.</summary>
/// <param name="CookedOn">The calendar date the member cooked it, under the same rules as a new entry's.</param>
/// <param name="Scale">The factor the recipe was scaled by. Omitted means 1.</param>
/// <param name="Note">A note, at most 1000 characters. Omitted or blank removes it.</param>
/// <param name="Verdicts">Every verdict the entry holds afterwards; one left out is removed.</param>
public sealed record CookLogEntryChanges(
    DateOnly? CookedOn,
    Fraction? Scale,
    string? Note,
    IReadOnlyList<CookLogVerdictRequest>? Verdicts
);
