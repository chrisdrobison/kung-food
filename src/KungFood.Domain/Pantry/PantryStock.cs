using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>
/// A catalogue food in one location. <paramref name="Amount"/> is an exact quantity the household chose to keep, or null when it
/// only says have, low or out. <paramref name="UseBy"/> is the day it should be used by; only a stock that is not out has one.
/// </summary>
public sealed record PantryStock(
    Guid Id,
    string FoodId,
    StockState State,
    Quantity? Amount,
    DateOnly? UseBy = null
);
