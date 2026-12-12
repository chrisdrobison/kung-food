using KungFood.Domain.Households;
using KungFood.Domain.Shopping;

namespace KungFood.Application.Shopping;

/// <summary>
/// Applies up to <see cref="ShoppingBatch.MaxChanges"/> changes in order as one change to the list, with one notice. A batch with a
/// removal changes nothing unless <paramref name="Confirm"/> is true; the answer then names what it would remove.
/// </summary>
public sealed record UpdateShoppingList(
    Caller Caller,
    IReadOnlyList<ShoppingChange> Changes,
    bool Confirm = false
) : IHouseholdScoped;
