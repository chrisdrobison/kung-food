namespace KungFood.Domain.Models;

/// <summary>What every household together may spend on model calls in a calendar month, in US dollars.</summary>
public sealed record ModelCeiling(decimal MonthlyUsd)
{
    /// <summary>True at or over the ceiling, so a ceiling of zero is reached at once.</summary>
    public bool IsReached(decimal spentUsd) => spentUsd >= MonthlyUsd;
}
