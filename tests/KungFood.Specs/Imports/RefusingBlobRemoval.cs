using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// A blob store that keeps and reads blobs but fails every removal, as a store that is down would.
internal sealed class RefusingBlobRemoval(IBlobStore inner) : IBlobStore
{
    public Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    ) => inner.StoreAsync(householdId, blob, cancellationToken);

    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) => inner.ReadAsync(householdId, id, cancellationToken);

    public Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) => throw new IOException("The blob store is down.");
}
