namespace KungFood.Application.CookLog;

/// <summary>
/// What a member gives for a cook log entry. A scale with neither part is 1. <paramref name="Verdicts"/> are the whole set the entry holds:
/// an eater with none has no verdict.
/// </summary>
public sealed record CookLogEntryInput(
    DateOnly? CookedOn,
    long? ScaleNumerator,
    long? ScaleDenominator,
    string? Note,
    IReadOnlyList<CookLogVerdictInput> Verdicts
);
