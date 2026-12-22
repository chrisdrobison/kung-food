namespace KungFood.Contracts;

/// <summary>The catalogue food an own item is.</summary>
/// <param name="FoodId">The catalogue food's id, as the foods search gives it.</param>
public sealed record PantryStockFoodLink(string? FoodId);
