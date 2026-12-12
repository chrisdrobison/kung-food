namespace KungFood.Domain.Shopping;

/// <summary>What became of one entry. <paramref name="Item"/> is the item it added or joined, checked, unchecked or took off (as it was); null for a refusal.</summary>
public sealed record ShoppingChangeOutcome(
    ShoppingChange Change,
    ShoppingChangeStatus Status,
    ShoppingItem? Item
);
