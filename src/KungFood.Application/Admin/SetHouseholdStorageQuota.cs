namespace KungFood.Application.Admin;

/// <summary>Sets one household's storage quota and records the change.</summary>
/// <param name="HouseholdId">The household.</param>
/// <param name="Mb">The quota in whole megabytes; null means no limit.</param>
public sealed record SetHouseholdStorageQuota(Guid AdminId, Guid HouseholdId, int? Mb);
