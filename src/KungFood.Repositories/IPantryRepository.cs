using KungFood.Domain.Pantry;

namespace KungFood.Repositories;

/// <summary>
/// Where each household's pantry is kept: one pantry per household, made on first use, with its locations and their stock.
/// Another household's pantry is never reachable.
/// </summary>
public interface IPantryRepository
{
    /// <summary>The household's pantry, empty when it has none yet. Nothing is made.</summary>
    Task<HouseholdPantry> GetAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes the pantry if the household has none, holds it so no other change runs at once, gives it to <paramref name="change"/> and
    /// keeps what that returns. Nothing is kept, and null is returned, when <paramref name="change"/> returns null. Returns the pantry as kept.
    /// </summary>
    Task<HouseholdPantry?> UpdateAsync(
        Guid householdId,
        Func<HouseholdPantry, HouseholdPantry?> change,
        CancellationToken cancellationToken = default
    );
}
