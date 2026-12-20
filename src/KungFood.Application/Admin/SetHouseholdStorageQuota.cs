namespace KungFood.Application.Admin;

/// <summary>Gives one household its own storage quota, and records it. Answers <c>Result</c>; an amount that is not from 1 to 1,048,576 MB is <see cref="StorageQuotaInvalid"/>, an unknown household is <c>NoSuchHousehold</c>. Saving what is already there changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing it.</param>
/// <param name="HouseholdId">The household.</param>
/// <param name="Mb">The quota in whole megabytes; null means no limit.</param>
public sealed record SetHouseholdStorageQuota(Guid AdminId, Guid HouseholdId, int? Mb);
