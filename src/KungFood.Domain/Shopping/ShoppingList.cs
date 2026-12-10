namespace KungFood.Domain.Shopping;

/// <summary>A household's shopping list, made on first use. Items are in the order they were added.</summary>
public sealed record ShoppingList(IReadOnlyList<ShoppingItem> Items)
{
    public static ShoppingList Empty { get; } = new([]);
}
