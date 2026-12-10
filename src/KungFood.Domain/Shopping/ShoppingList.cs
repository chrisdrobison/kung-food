namespace KungFood.Domain.Shopping;

/// <summary>
/// A household's shopping list, made on first use. Items are in the order they were added. The version is 0 for a list nobody has
/// used and goes up by one with every change that is kept.
/// </summary>
public sealed record ShoppingList(IReadOnlyList<ShoppingItem> Items, long Version = 0)
{
    public static ShoppingList Empty { get; } = new([]);
}
