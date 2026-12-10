using KungFood.Domain.Shopping;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Shopping lists held in memory, one per household. A change runs one at a time, as the row lock makes it in Postgres.</summary>
public sealed class InMemoryShoppingListRepository : IShoppingListRepository
{
    private readonly object _lock = new();
    private readonly Dictionary<Guid, ShoppingList> _kept = [];

    public Task<ShoppingList> GetAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(_kept.GetValueOrDefault(householdId) ?? ShoppingList.Empty);
    }

    public Task<ShoppingList?> UpdateAsync(
        Guid householdId,
        Func<ShoppingList, ShoppingList?> change,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            var current = _kept.GetValueOrDefault(householdId) ?? ShoppingList.Empty;
            _kept.TryAdd(householdId, current);
            var changed = change(current);
            if (changed is null)
                return Task.FromResult<ShoppingList?>(null);
            var kept = changed with { Version = current.Version + 1 };
            _kept[householdId] = kept;
            return Task.FromResult<ShoppingList?>(kept);
        }
    }
}
