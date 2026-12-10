using KungFood.Domain.Shopping;

namespace KungFood.Repositories;

/// <summary>
/// Where each household's shopping list is kept: one list per household, made on first use, with its items and their contributions.
/// Another household's list is never reachable.
/// </summary>
public interface IShoppingListRepository
{
    /// <summary>The household's list, empty when it has none yet. Nothing is made.</summary>
    Task<ShoppingList> GetAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes the list if the household has none, holds it so no other change runs at once, gives it to <paramref name="change"/> and
    /// keeps what that returns. Nothing is kept, and null is returned, when <paramref name="change"/> returns null. Returns the list as kept.
    /// </summary>
    Task<ShoppingList?> UpdateAsync(
        Guid householdId,
        Func<ShoppingList, ShoppingList?> change,
        CancellationToken cancellationToken = default
    );
}
