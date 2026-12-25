using KungFood.Domain.Menus;

namespace KungFood.Repositories;

/// <summary>Where each household's menus are kept. Another household's menu reads as absent.</summary>
public interface IMenuRepository
{
    /// <summary>The household's menus by date, then serving time, then id, each with its dishes in order.</summary>
    Task<IReadOnlyList<Menu>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The menu with its dishes in order, or null.</summary>
    Task<Menu?> FindAsync(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps the menu unless the household already has <paramref name="limit"/> menus; returns whether it did. Two at once take turns.</summary>
    Task<bool> AddAsync(
        Guid householdId,
        Menu menu,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Holds the menu so no other change to it runs at once, gives it to <paramref name="change"/> and keeps what that returns.
    /// Nothing is kept when <paramref name="change"/> returns null. Returns the menu as kept, or null when there is no such menu or nothing was kept.
    /// </summary>
    Task<Menu?> UpdateAsync(
        Guid householdId,
        Guid menuId,
        Func<Menu, Menu?> change,
        CancellationToken cancellationToken = default
    );

    /// <summary>Deletes the menu with its dishes; returns whether there was one.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken = default
    );
}
