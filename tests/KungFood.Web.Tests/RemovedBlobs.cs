using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Web.Tests;

// A blob store that keeps nothing and remembers which blobs it was asked to remove.
internal sealed class RemovedBlobs : IBlobStore
{
    public List<(Guid Household, BlobId Id)> Removed { get; } = [];

    public Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        Removed.Add((householdId, id));
        return Task.FromResult(true);
    }
}
