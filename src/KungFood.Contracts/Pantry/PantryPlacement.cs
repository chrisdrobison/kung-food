namespace KungFood.Contracts;

/// <summary>A catalogue food or an own item to have in a location. Exactly one of `foodId` and `name` is given.</summary>
/// <param name="LocationId">The location's id.</param>
/// <param name="FoodId">The catalogue food's id, as the foods search gives it.</param>
/// <param name="Barcode">The barcode of the product the food was put in by, as scanned. When given and valid, the household remembers it as this food, or not at all for an own item; an invalid one refuses the whole request.</param>
/// <param name="Name">An own item's name, 1 to 100 characters. A name that is exactly a catalogue food's is that food.</param>
public sealed record PantryPlacement(
    Guid LocationId,
    string? FoodId = null,
    string? Barcode = null,
    string? Name = null
);
