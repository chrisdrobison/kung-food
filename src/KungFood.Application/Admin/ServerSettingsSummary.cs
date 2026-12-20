namespace KungFood.Application.Admin;

/// <param name="ModelBudgetUsd">What a household without a budget of its own may spend on models a month: the saved default, else the configured one.</param>
/// <param name="StorageQuotaMb">What a household without a quota of its own may store, in whole megabytes: the saved default, else the configured one; null is no limit.</param>
/// <param name="ModelCeilingUsd">The most every household together may spend on models a month, in US dollars; null is no ceiling.</param>
public sealed record ServerSettingsSummary(
    decimal ModelBudgetUsd,
    int? StorageQuotaMb,
    decimal? ModelCeilingUsd
);
