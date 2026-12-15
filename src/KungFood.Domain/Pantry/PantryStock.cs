using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>
/// A catalogue food in one location. <paramref name="Amount"/> is an exact quantity the household chose to keep, or null when it
/// only says have, low or out.
/// </summary>
public sealed record PantryStock(Guid Id, string FoodId, StockState State, Quantity? Amount);
