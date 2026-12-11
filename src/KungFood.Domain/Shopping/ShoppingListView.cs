namespace KungFood.Domain.Shopping;

/// <summary>The list as it is read: items grouped by the catalogue's aisles in the catalogue's order, the unknown ones last, and the list's version.</summary>
public sealed record ShoppingListView(IReadOnlyList<ShoppingAisle> Aisles, long Version);
