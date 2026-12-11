using KungFood.Domain.Live;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Records every notice a household's devices would get, in the order they were given.</summary>
public sealed class InMemoryHouseholdNotices : IHouseholdNotices
{
    private readonly object _lock = new();
    private readonly List<HouseholdNotice> _sent = [];

    public IReadOnlyList<HouseholdNotice> Sent
    {
        get
        {
            lock (_lock)
                return [.. _sent];
        }
    }

    public Task ChangedAsync(
        Guid householdId,
        LiveEntity entity,
        long version,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            _sent.Add(new HouseholdNotice(householdId, entity, version));
        return Task.CompletedTask;
    }
}
