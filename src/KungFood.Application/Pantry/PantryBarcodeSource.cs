namespace KungFood.Application.Pantry;

/// <summary>Where a barcode's proposed food, or its not being found, came from.</summary>
public enum PantryBarcodeSource
{
    /// <summary>The household confirmed this food for the barcode before.</summary>
    Household,

    OpenFoodFacts,

    /// <summary>Nobody knows the barcode, or looking it up outside is switched off.</summary>
    None,
}
