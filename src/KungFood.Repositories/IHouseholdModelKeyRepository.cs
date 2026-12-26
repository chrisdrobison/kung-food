using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>Keeps each household's own model key, sealed: one per household.</summary>
public interface IHouseholdModelKeyRepository
{
    /// <summary>Seals and keeps the key in place of any the household had, and answers what is now kept.</summary>
    Task<SavedHouseholdModelKey> SaveAsync(
        Guid householdId,
        HouseholdModelKey key,
        DateTimeOffset savedAt,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's key, or null when it has none. A key that does not open is answered as needing saving again, never thrown.</summary>
    Task<StoredHouseholdModelKey?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Forgets the household's key; nothing happens when it has none.</summary>
    Task RemoveAsync(Guid householdId, CancellationToken cancellationToken = default);
}
