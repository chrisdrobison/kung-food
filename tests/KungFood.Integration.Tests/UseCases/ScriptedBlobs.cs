using System.Collections.Concurrent;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The blob store of the use-case system: the real one, with a record of what each household holds and failures a test may switch on
/// for its own household. A household belongs to one test, so tests that share the system never share a failure.
/// </summary>
public sealed class ScriptedBlobs(IBlobStore inner) : IBlobStore
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, byte>> _held = new();
    private readonly ConcurrentDictionary<Guid, int> _storesLeft = new();
    private readonly ConcurrentDictionary<Guid, int> _stored = new();
    private readonly ConcurrentDictionary<Guid, bool> _refusingRemovals = new();
    private readonly ConcurrentDictionary<Guid, int> _reads = new();

    /// <summary>How many blobs the household holds, as the calls through this store left them.</summary>
    public int CountHeldBlobs(Guid householdId) =>
        _held.TryGetValue(householdId, out var ids) ? ids.Count : 0;

    /// <summary>How many blobs the household has had stored, whether or not they are still held.</summary>
    public int CountStores(Guid householdId) => _stored.GetValueOrDefault(householdId);

    /// <summary>How many reads of a blob the household has made.</summary>
    public int CountReads(Guid householdId) => _reads.GetValueOrDefault(householdId);

    /// <summary>The household's store fails every store after this many more.</summary>
    public void FailStoresAfter(Guid householdId, int stores) => _storesLeft[householdId] = stores;

    public void RefuseRemovals(Guid householdId) => _refusingRemovals[householdId] = true;

    public void AllowRemovals(Guid householdId) => _refusingRemovals[householdId] = false;

    public async Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    )
    {
        if (_storesLeft.TryGetValue(householdId, out _))
        {
            var left = _storesLeft.AddOrUpdate(householdId, 0, (_, n) => n - 1);
            if (left < 0)
                throw new IOException("The blob store is down.");
        }

        var id = await inner.StoreAsync(householdId, blob, cancellationToken);
        _held.GetOrAdd(householdId, _ => new())[id.Value] = 0;
        _stored.AddOrUpdate(householdId, 1, (_, n) => n + 1);
        return id;
    }

    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        _reads.AddOrUpdate(householdId, 1, (_, n) => n + 1);
        return inner.ReadAsync(householdId, id, cancellationToken);
    }

    public async Task RemoveAllAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        if (_refusingRemovals.GetValueOrDefault(householdId))
            throw new IOException("The blob store is down.");

        await inner.RemoveAllAsync(householdId, cancellationToken);
        _held.TryRemove(householdId, out _);
    }

    public async Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        if (_refusingRemovals.GetValueOrDefault(householdId))
            throw new IOException("The blob store is down.");

        var removed = await inner.RemoveAsync(householdId, id, cancellationToken);
        if (_held.TryGetValue(householdId, out var ids))
            ids.TryRemove(id.Value, out _);
        return removed;
    }
}
