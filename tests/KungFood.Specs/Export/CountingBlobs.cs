using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Specs.Export;

// Counts the reads of the blob store it stands over.
internal sealed class CountingBlobs
{
    private int _reads;

    public int Reads => _reads;

    public IBlobStore Over(IBlobStore inner) =>
        new Counting(inner, () => Interlocked.Increment(ref _reads));

    private sealed class Counting(IBlobStore inner, Action counted) : IBlobStore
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
        )
        {
            counted();
            return inner.ReadAsync(householdId, id, cancellationToken);
        }

        public Task<bool> RemoveAsync(
            Guid householdId,
            BlobId id,
            CancellationToken cancellationToken = default
        ) => inner.RemoveAsync(householdId, id, cancellationToken);
    }
}
