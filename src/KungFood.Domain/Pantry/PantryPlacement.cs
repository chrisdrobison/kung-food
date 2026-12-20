namespace KungFood.Domain.Pantry;

/// <summary>A catalogue food to have in a location, and the barcode of the product it was put in by, as the member scanned it.</summary>
public sealed record PantryPlacement(Guid LocationId, string FoodId, string? Barcode = null);
