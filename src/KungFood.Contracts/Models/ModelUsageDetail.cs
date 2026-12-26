namespace KungFood.Contracts;

/// <summary>What the household has spent on model calls this calendar month (UTC), against its monthly cap.</summary>
/// <param name="ModelConfigured">False when neither the server has a model provider set up nor the household has a key of its own; then nothing is spent and the figures only repeat the cap.</param>
/// <param name="BudgetSpent">True at or over the cap, so no model is asked until `ResetsAt`; a cap of zero is always spent.</param>
/// <param name="ServerPaused">True when the server has a model ceiling and every household together has reached it this month, so no model is asked until `ResetsAt`.</param>
/// <param name="SpentUsd">What this month's calls cost, in US dollars, exactly as recorded.</param>
/// <param name="CapUsd">The most the household may spend in a month, in US dollars.</param>
/// <param name="Calls">How many calls are counted.</param>
/// <param name="ResetsAt">The first instant of next month, when spending starts again from nothing.</param>
public sealed record ModelUsageDetail(
    bool ModelConfigured,
    bool BudgetSpent,
    bool ServerPaused,
    decimal SpentUsd,
    decimal CapUsd,
    int Calls,
    DateTimeOffset ResetsAt
);
