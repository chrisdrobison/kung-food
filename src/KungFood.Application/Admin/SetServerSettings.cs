namespace KungFood.Application.Admin;

/// <summary>Saves all server settings if every one is valid, recording those that changed.</summary>
/// <param name="ModelBudgetUsd">The default monthly model budget, in US dollars.</param>
/// <param name="StorageQuotaMb">The default storage quota in whole megabytes; null means no limit.</param>
/// <param name="ModelCeilingUsd">The most every household together may spend on models a month, in US dollars; null means no ceiling.</param>
public sealed record SetServerSettings(
    Guid AdminId,
    decimal ModelBudgetUsd,
    int? StorageQuotaMb,
    decimal? ModelCeilingUsd
);
