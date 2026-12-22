namespace KungFood.Contracts;

/// <summary>What a scanned barcode came to. Nothing is stored by asking.</summary>
/// <param name="Barcode">The barcode as the server reads it: 13 digits, or 8 for an EAN-8.</param>
/// <param name="Source">Where the answer came from.</param>
/// <param name="Food">The catalogue food proposed, or none.</param>
/// <param name="ProductName">The product's name as plain text when Open Food Facts gave one, or none.</param>
public sealed record PantryBarcodeLookupDetail(
    string Barcode,
    PantryBarcodeSource Source,
    ProposedPantryFoodDetail? Food,
    string? ProductName
);
