namespace KungFood.DataSources.OpenFoodFacts;

/// <summary>Looking up the barcode of a scanned product in Open Food Facts.</summary>
public sealed class OpenFoodFactsOptions
{
    public const string Section = "OpenFoodFacts";

    public const string DefaultBaseUrl = "https://world.openfoodfacts.org";

    /// <summary>Where Open Food Facts is. Only for pointing the server at a stand-in or a mirror; it must be https, except an http address on a loopback host.</summary>
    public string BaseUrl { get; init; } = DefaultBaseUrl;

    /// <summary>Set to false and the instance asks nobody outside about a barcode: a barcode no household has confirmed is then unknown.</summary>
    public bool Enabled { get; init; } = true;
}
