using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;

namespace KungFood.Repositories;

/// <summary>The ledger of every blob a household stores, with its size. Another household's rows are never seen, except by the two methods the storage checks use above every household.</summary>
public interface IStoredBlobRepository
{
    /// <summary>Records the blob. A row already there for it is replaced.</summary>
    Task AddAsync(Guid householdId, StoredBlob blob, CancellationToken cancellationToken = default);

    /// <summary>Removes the blob's row and answers true, or answers false when there is none.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    );

    /// <summary>The sum of the household's rows' bytes.</summary>
    Task<long> TotalBytesAsync(Guid householdId, CancellationToken cancellationToken = default);

    Task<StoredBlob?> FindAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every household's rows stored before the time.</summary>
    Task<IReadOnlyList<StoredBlob>> ListStoredBeforeAsync(
        DateTimeOffset before,
        CancellationToken cancellationToken = default
    );

    /// <summary>Adds the rows that are not there yet and leaves the rest, in households that exist. Answers how many it added.</summary>
    Task<int> AddMissingAsync(
        IReadOnlyCollection<StoredBlob> found,
        CancellationToken cancellationToken = default
    );
}
