using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Specs.RecipePhotos;

// A blob store that stops storing after a number of blobs, and can refuse removals, as a store that goes down would.
internal sealed class FailingBlobStore(IBlobStore inner, int storesBeforeFailing) : IBlobStore
{
    private int _stores;

    public bool RefusesRemoval { get; set; }

    public Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    ) =>
        Interlocked.Increment(ref _stores) > storesBeforeFailing
            ? throw new IOException("The blob store is down.")
            : inner.StoreAsync(householdId, blob, cancellationToken);

    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) => inner.ReadAsync(householdId, id, cancellationToken);

    public Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) =>
        RefusesRemoval
            ? throw new IOException("The blob store is down.")
            : inner.RemoveAsync(householdId, id, cancellationToken);
}
