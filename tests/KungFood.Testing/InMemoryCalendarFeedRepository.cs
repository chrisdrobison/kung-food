using KungFood.Domain.Calendar;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Calendar feeds held in memory, one per household, each with only the hash of its secret.</summary>
public sealed class InMemoryCalendarFeedRepository : ICalendarFeedRepository
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Kept> _kept = [];

    public IReadOnlyList<byte[]> StoredHashes
    {
        get
        {
            lock (_lock)
                return [.. _kept.Values.Select(k => k.Hash)];
        }
    }

    public Task<CalendarFeed?> GetAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(_kept.GetValueOrDefault(householdId)?.Feed);
    }

    public Task<bool> TurnOnAsync(
        Guid householdId,
        byte[] secretHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept.TryAdd(householdId, new Kept(new CalendarFeed(householdId, now), secretHash))
            );
    }

    public Task<CalendarFeed?> ReplaceAsync(
        Guid householdId,
        byte[] secretHash,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            if (!_kept.TryGetValue(householdId, out var found))
                return Task.FromResult<CalendarFeed?>(null);
            _kept[householdId] = found with { Hash = secretHash };
            return Task.FromResult<CalendarFeed?>(found.Feed);
        }
    }

    public Task<bool> TurnOffAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
            return Task.FromResult(_kept.Remove(householdId));
    }

    public Task<Guid?> FindHouseholdAsync(
        byte[] secretHash,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept
                    .Where(k => k.Value.Hash.AsSpan().SequenceEqual(secretHash))
                    .Select(k => (Guid?)k.Key)
                    .FirstOrDefault()
            );
    }

    private sealed record Kept(CalendarFeed Feed, byte[] Hash);
}
