namespace KungFood.Domain.Shopping;

/// <summary>
/// The answer to a batch. When <paramref name="Applied"/> is false the batch had a removal nobody confirmed and changed nothing:
/// <paramref name="Outcomes"/> is empty and <paramref name="WouldRemove"/> names the items the removals would take off.
/// </summary>
public sealed record ShoppingListUpdate(
    bool Applied,
    IReadOnlyList<ShoppingChangeOutcome> Outcomes,
    IReadOnlyList<ShoppingItem> WouldRemove,
    ShoppingListView List
);
