using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>Where a scanned barcode's answer came from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PantryBarcodeSource
{
    /// <summary>The household confirmed this food for the barcode before.</summary>
    [JsonStringEnumMemberName("household")]
    Household,

    /// <summary>Open Food Facts knows the product.</summary>
    [JsonStringEnumMemberName("openFoodFacts")]
    OpenFoodFacts,

    /// <summary>Nobody knows the barcode, or looking it up outside is switched off.</summary>
    [JsonStringEnumMemberName("none")]
    None,
}
