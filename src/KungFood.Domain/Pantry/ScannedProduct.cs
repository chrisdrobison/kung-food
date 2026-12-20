namespace KungFood.Domain.Pantry;

/// <summary>
/// What a product database says of a barcode. Categories are tags such as <c>en:canned-chickpeas</c>, the most general first, as
/// Open Food Facts lists them.
/// </summary>
public sealed record ScannedProduct(
    string? ProductName,
    string? GenericName,
    IReadOnlyList<string> Categories
);
