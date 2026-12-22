using KungFood.Domain.Admin;
using KungFood.Domain.Storage;

namespace KungFood.Repositories;

/// <summary>
/// The storage quotas an admin saved. A quota is whole megabytes, where 0 is no limit and null is never saved.
/// Every write takes the server settings lock and records the admin action in the same transaction.
/// </summary>
public interface IStorageQuotaRepository
{
    /// <summary>The household's own quota and the server's saved default, in one read.</summary>
    Task<StoredStorageQuotas> GetForHouseholdAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    Task<int?> FindSavedDefaultAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the default. Saving the value it already has records nothing.</summary>
    Task<AdminActionResult> SetDefaultAsync(
        Guid adminId,
        int megabytes,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Saves the household's own quota, or removes it when <paramref name="megabytes"/> is null. Saving what it already has records
    /// nothing.
    /// </summary>
    Task<AdminActionResult> SetHouseholdQuotaAsync(
        Guid adminId,
        Guid householdId,
        int? megabytes,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
