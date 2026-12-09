namespace KungFood.Domain.Models;

/// <summary>What a household may spend on model calls in a calendar month, in US dollars.</summary>
public sealed record ModelBudget
{
    public const decimal DefaultMonthlyCapUsd = 1.00m;

    public ModelBudget(decimal monthlyCapUsd = DefaultMonthlyCapUsd)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(monthlyCapUsd);
        MonthlyCapUsd = monthlyCapUsd;
    }

    public decimal MonthlyCapUsd { get; }

    /// <summary>True at or over the cap, so a cap of zero refuses every call.</summary>
    public bool IsSpent(decimal spentUsd) => spentUsd >= MonthlyCapUsd;
}
