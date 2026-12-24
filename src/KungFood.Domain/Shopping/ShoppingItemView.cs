using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>
/// An item with the amount to buy, worked out when read: what its contributions come to, or the amount the household set.
/// <paramref name="Needed"/> is the sum of the contributions, given only when the amount was changed.
/// </summary>
public sealed record ShoppingItemView(
    ShoppingItem Item,
    ShoppingAmount Amount,
    ShoppingAmount? Needed = null
);
