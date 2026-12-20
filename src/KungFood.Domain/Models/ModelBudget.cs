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

    public const decimal MaxMonthlyCapUsd = 10_000m;

    public decimal MonthlyCapUsd { get; }

    /// <summary>True for an amount from $0 to $10,000 in whole cents.</summary>
    public static bool IsValidAmount(decimal usd) =>
        usd is >= 0 and <= MaxMonthlyCapUsd && decimal.Round(usd, 2) == usd;

    /// <summary>True at or over the cap, so a cap of zero refuses every call.</summary>
    public bool IsSpent(decimal spentUsd) => spentUsd >= MonthlyCapUsd;
}
