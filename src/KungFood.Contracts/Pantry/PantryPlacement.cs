namespace KungFood.Contracts;

/// <summary>A catalogue food to have in a location.</summary>
/// <param name="FoodId">The catalogue food's id, as the foods search gives it.</param>
/// <param name="LocationId">The location's id.</param>
/// <param name="Barcode">The barcode of the product the food was put in by, as scanned. When given and valid, the household remembers it as this food; an invalid one refuses the whole request.</param>
public sealed record PantryPlacement(string? FoodId, Guid LocationId, string? Barcode = null);
