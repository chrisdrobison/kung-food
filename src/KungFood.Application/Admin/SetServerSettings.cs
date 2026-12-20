namespace KungFood.Application.Admin;

/// <summary>Saves the settings of the whole server from the admin Settings page: each is checked first, and nothing is saved unless every one is valid; then each is saved, and recorded only when it changed. Answers <c>Result</c>; <see cref="BudgetInvalid"/> (for the budget or the ceiling) or <see cref="StorageQuotaInvalid"/>. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing them.</param>
/// <param name="ModelBudgetUsd">The default monthly model budget, in US dollars.</param>
/// <param name="StorageQuotaMb">The default storage quota in whole megabytes; null means no limit.</param>
/// <param name="ModelCeilingUsd">The most every household together may spend on models a month, in US dollars; null means no ceiling.</param>
public sealed record SetServerSettings(
    Guid AdminId,
    decimal ModelBudgetUsd,
    int? StorageQuotaMb,
    decimal? ModelCeilingUsd
);
