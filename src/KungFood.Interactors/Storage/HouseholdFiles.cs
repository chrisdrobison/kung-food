using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;
using KungFood.Repositories;

namespace KungFood.Interactors.Storage;

/// <summary>
/// The only way an interactor reaches the blob store: every blob a household stores is also recorded in its storage ledger with its size,
/// and removed from it with the blob. A handler takes it as a parameter, as it takes a repository.
/// </summary>
public sealed class HouseholdFiles(
    IBlobStore blobs,
    IStoredBlobRepository ledger,
    TimeProvider clock
)
{
    /// <summary>Keeps the blob and records its size. When the record cannot be made the blob is removed again and the failure goes on.</summary>
    public async Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        BlobKind kind,
        CancellationToken cancellationToken = default
    )
    {
        var id = await blobs.StoreAsync(householdId, blob, cancellationToken);
        try
        {
            await ledger.AddAsync(
                householdId,
                new StoredBlob(householdId, id, blob.Content.LongLength, kind, clock.GetUtcNow()),
                cancellationToken
            );
        }
        catch
        {
            await blobs.RemoveAsync(householdId, id, CancellationToken.None);
            throw;
        }

        return id;
    }

    /// <summary>The blob, or null when the household has none. Another household's blob can be read too, as cookbook sharing does.</summary>
    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) => blobs.ReadAsync(householdId, id, cancellationToken);

    /// <summary>Removes every blob the household has. The ledger rows are left: they go with the household's row, so a run again still counts them.</summary>
    public Task RemoveAllAsync(Guid householdId, CancellationToken cancellationToken = default) =>
        blobs.RemoveAllAsync(householdId, cancellationToken);

    /// <summary>Removes the blob, then its record, even when the blob was already gone. Answers whether the blob was there.</summary>
    public async Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        var removed = await blobs.RemoveAsync(householdId, id, cancellationToken);
        await ledger.RemoveAsync(householdId, id, cancellationToken);
        return removed;
    }
}
