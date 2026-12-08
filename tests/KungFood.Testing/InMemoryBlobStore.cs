using System.Collections.Concurrent;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Testing;

public sealed class InMemoryBlobStore : IBlobStore
{
    private readonly ConcurrentDictionary<(Guid, BlobId), Blob> _blobs = new();

    public int Count => _blobs.Count;

    public Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    )
    {
        var id = new BlobId(Guid.CreateVersion7());
        _blobs[(householdId, id)] = blob with { Content = [.. blob.Content] };
        return Task.FromResult(id);
    }

    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _blobs.TryGetValue((householdId, id), out var blob)
                ? blob with
                {
                    Content = [.. blob.Content],
                }
                : null
        );

    public Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(_blobs.TryRemove((householdId, id), out _));
}
