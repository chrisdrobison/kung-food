namespace KungFood.Contracts;

/// <summary>The household's shopping list.</summary>
/// <param name="Aisles">The aisles that have items, in the catalogue's aisle order; the items the catalogue does not know come last, in an aisle with no name. Empty for a list with no items.</param>
public sealed record ShoppingListDetail(IReadOnlyList<ShoppingAisleDetail> Aisles);
