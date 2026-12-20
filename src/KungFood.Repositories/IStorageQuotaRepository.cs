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
    Task<StoredStorageQuotas> ForHouseholdAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    Task<int?> SavedDefaultAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the default; what is already saved changes and records nothing.</summary>
    Task<AdminChange> SetDefaultAsync(
        Guid adminId,
        int megabytes,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Saves the household's own quota, or takes it away when <paramref name="megabytes"/> is null; what is already there changes and records nothing. An unknown household is <see cref="AdminChange.NoSuchHousehold"/>.</summary>
    Task<AdminChange> SetHouseholdAsync(
        Guid adminId,
        Guid householdId,
        int? megabytes,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
