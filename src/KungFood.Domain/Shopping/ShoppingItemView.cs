using KungFood.Kitchen;

namespace KungFood.Domain.Shopping;

/// <summary>An item with what its contributions come to, worked out when read.</summary>
public sealed record ShoppingItemView(ShoppingItem Item, ShoppingAmount Amount);
