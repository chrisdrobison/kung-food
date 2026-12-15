namespace KungFood.Domain.Pantry;

/// <summary>A catalogue food to have in a location.</summary>
public sealed record PantryPlacement(Guid LocationId, string FoodId);
