using KungFood.Domain.Blobs;

namespace KungFood.Repositories;

/// <summary>Where a household's files are kept: photos, uploads and the originals behind imported recipes.</summary>
public interface IBlobStore
{
    /// <summary>Keeps the blob for the household and returns the id it was issued.</summary>
    Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    );

    /// <summary>The blob with this id in this household, or null when the household has none. Another household's blob is never returned.</summary>
    Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes every blob the household has, however many, and nothing of any other household. Does nothing for a household with none, and can be run again after a failure part way.</summary>
    Task RemoveAllAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Removes the blob and answers true, or answers false when the household has no such blob. Another household's blob is never removed.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    );
}
