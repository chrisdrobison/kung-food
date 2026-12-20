namespace KungFood.Contracts;

/// <summary>The settings of the whole server that an admin can change.</summary>
/// <param name="ModelBudgetUsd">What each household may spend on models a month, in US dollars, unless it has its own budget. From 0 to 10000, in whole cents.</param>
/// <param name="StorageQuotaMb">What each household may store, in whole megabytes (1 MB is 1,048,576 bytes), unless it has its own quota. From 1 to 1048576; null means no limit.</param>
/// <param name="ModelCeilingUsd">The most every household together may spend on models a month, in US dollars, whatever each one's budget. From 0 to 10000, in whole cents; null means no ceiling, and 0 pauses built-in AI on the whole server.</param>
public sealed record AdminSettings(
    decimal ModelBudgetUsd,
    int? StorageQuotaMb,
    decimal? ModelCeilingUsd
);
