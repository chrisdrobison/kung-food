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

    /// <summary>
    /// As the first <c>UpdateAsync</c>, for a change that may be refused or leave the pantry as it is. Unless the change is refused,
    /// <paramref name="remember"/> is kept in the same transaction, a barcode already remembered taking the new food, and when the
    /// change keeps nothing the pantry's version stays. Returns the pantry as kept, or null when the change kept none.
    /// </summary>
    Task<HouseholdPantry?> UpdateAsync(
        Guid householdId,
        Func<HouseholdPantry, PantryChange> change,
        IReadOnlyList<RememberedBarcode> remember,
        CancellationToken cancellationToken = default
    );

    /// <summary>The catalogue food id the household confirmed for the barcode, or null.</summary>
    Task<string?> FoodOfBarcodeAsync(
        Guid householdId,
        Barcode barcode,
        CancellationToken cancellationToken = default
    );
}
