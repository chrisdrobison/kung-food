namespace KungFood.Contracts;

/// <summary>A catalogue food to have in a location.</summary>
/// <param name="FoodId">The catalogue food's id, as the foods search gives it.</param>
/// <param name="LocationId">The location's id.</param>
public sealed record PantryPlacement(string? FoodId, Guid LocationId);
