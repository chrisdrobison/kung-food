using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>What a barcode came to: the normalised barcode, where the answer came from, the food proposed if any, and the product's name as plain text when Open Food Facts gave one.</summary>
public sealed record PantryBarcodeLookup(
    string Barcode,
    PantryBarcodeSource Source,
    PantryPhotoFood? Food,
    string? ProductName
);
