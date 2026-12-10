using KungFood.Domain.Foods;

namespace KungFood.Domain.Shopping;

/// <summary>The items of one aisle, unchecked first and each by name. <paramref name="Aisle"/> is null for the items the catalogue does not know.</summary>
public sealed record ShoppingAisle(FoodAisle? Aisle, IReadOnlyList<ShoppingItemView> Items);
