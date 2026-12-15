namespace KungFood.Contracts;

/// <summary>A place the household keeps food, with its stock.</summary>
/// <param name="Id">The location's id.</param>
/// <param name="Name">The name the household gave it.</param>
/// <param name="Stock">The foods in it, by name.</param>
public sealed record PantryLocationDetail(
    Guid Id,
    string Name,
    IReadOnlyList<PantryStockDetail> Stock
);
