using KungFood.Domain.Eaters;

namespace KungFood.Repositories;

/// <summary>
/// Where eaters are kept: those with no login, and the dietary flags of members. A member with no flags has no entry;
/// the household's members are read through <see cref="IHouseholdRepository"/>.
/// </summary>
public interface IEaterRepository
{
    /// <summary>The entries kept for the household, in a stable order.</summary>
    Task<IReadOnlyList<Eater>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The entry with this id in the household, or null when there is none there.</summary>
    Task<Eater?> FindAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Adds the eater to the household, or replaces the entry with the same id.</summary>
    Task SaveAsync(Guid householdId, Eater eater, CancellationToken cancellationToken = default);

    /// <summary>Removes the entry; false when the household has none with that id.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    );
}
