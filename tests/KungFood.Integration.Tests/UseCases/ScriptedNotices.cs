using System.Collections.Concurrent;
using KungFood.Domain.Live;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The notices port of the use-case system: the real SignalR one, with a record of the notices each household's devices were sent,
/// since no device is connected to read them. A household belongs to one test, so tests that share the system never share a record.
/// </summary>
public sealed class ScriptedNotices(ILiveNotices inner) : ILiveNotices
{
    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<HouseholdNotice>> _sent = new();

    public IReadOnlyList<HouseholdNotice> GetNoticesSentTo(Guid householdId) =>
        _sent.TryGetValue(householdId, out var notices) ? [.. notices] : [];

    public async Task NotifyChangedAsync(
        Guid householdId,
        LiveEntity entity,
        long version,
        CancellationToken cancellationToken = default
    )
    {
        _sent
            .GetOrAdd(householdId, _ => new())
            .Enqueue(new HouseholdNotice(householdId, entity, version));
        await inner.NotifyChangedAsync(householdId, entity, version, cancellationToken);
    }
}
