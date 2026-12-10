namespace KungFood.Contracts;

/// <summary>The household's shopping list.</summary>
/// <param name="Aisles">The aisles that have items, in the catalogue's aisle order; the items the catalogue does not know come last, in an aisle with no name. Empty for a list with no items.</param>
/// <param name="Version">Starts at 0 for a list nobody has used and goes up by one with every change that is kept. A notice that carries a version no higher than this one has already been caught up with.</param>
public sealed record ShoppingListDetail(IReadOnlyList<ShoppingAisleDetail> Aisles, long Version);
