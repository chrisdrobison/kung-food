using KungFood.Contracts;

namespace KungFood.SampleData.Model;

/// <summary>A catalogue food, or an own item when it names no <see cref="Food"/>.</summary>
public sealed record PantryFoodData(
    string? Name,
    string? Food,
    StockState State,
    string? Quantity,
    string? Unit
);
