namespace KungFood.Application.Admin;

/// <summary>Takes a household's own storage quota away, so it has the server's default, and records it. Answers <c>Result</c>; an unknown household is <c>NoSuchHousehold</c>. A household with no quota of its own changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing it.</param>
/// <param name="HouseholdId">The household.</param>
public sealed record ClearHouseholdStorageQuota(Guid AdminId, Guid HouseholdId);
