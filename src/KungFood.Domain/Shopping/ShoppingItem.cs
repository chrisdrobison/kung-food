namespace KungFood.Domain.Shopping;

/// <summary>
/// One thing to buy. <paramref name="FoodId"/> is the catalogue food the item was matched to when it was added, or null for an item the
/// catalogue does not know; <paramref name="Text"/> is its name. Every item has at least one contribution.
/// </summary>
public sealed record ShoppingItem(
    Guid Id,
    string? FoodId,
    string Text,
    bool Checked,
    DateTimeOffset AddedAt,
    IReadOnlyList<ShoppingContribution> Contributions
);
