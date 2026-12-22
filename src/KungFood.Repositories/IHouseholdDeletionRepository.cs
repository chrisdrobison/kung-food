using KungFood.Domain.Households;

namespace KungFood.Repositories;

/// <summary>An owner deleting the household they work in.</summary>
public interface IHouseholdDeletionRepository
{
    /// <summary>What the household holds, or null when there is no such household.</summary>
    Task<HouseholdDeletionPreview?> PreviewAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// In one transaction, with the members locked, marks the household suspended and being deleted (keeping an earlier time of either)
    /// and, unless it already was being deleted, writes a notice for every member but <paramref name="ownerId"/>.
    /// Answers false, writing nothing, when the household is gone or <paramref name="ownerId"/> is no longer an owner of it.
    /// </summary>
    Task<bool> RequestDeletionAsync(
        Guid householdId,
        Guid ownerId,
        string deletedBy,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
