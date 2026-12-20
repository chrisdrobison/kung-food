namespace KungFood.Application.Admin;

/// <summary>Saves the settings of the whole server from the admin Settings page: each is checked first, and nothing is saved unless every one is valid; then each is saved, and recorded only when it changed. Answers <c>Result</c>; <see cref="BudgetInvalid"/> or <see cref="StorageQuotaInvalid"/>. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing them.</param>
/// <param name="ModelBudgetUsd">The default monthly model budget, in US dollars.</param>
/// <param name="StorageQuotaMb">The default storage quota in whole megabytes; null means no limit.</param>
public sealed record SetServerSettings(Guid AdminId, decimal ModelBudgetUsd, int? StorageQuotaMb);
