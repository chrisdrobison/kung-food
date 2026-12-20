using KungFood.Domain.Foods;

namespace KungFood.Domain.Pantry;

/// <summary>
/// Which catalogue food a scanned product is. Pure: the first text that <see cref="FoodCatalogue.Match"/> takes for one food wins,
/// trying the English categories from the most specific to the most general, then the generic name, then the product name.
/// </summary>
public static class BarcodeProductMatch
{
    public const int MaxProductNameLength = 60;

    public static ProductMatch Of(ScannedProduct product, FoodCatalogue catalogue)
    {
        var food = Candidates(product).Select(catalogue.Match).FirstOrDefault(f => f is not null);
        return new ProductMatch(food, Cleaned(product.ProductName));
    }

    private static IEnumerable<string> Candidates(ScannedProduct product)
    {
        foreach (var tag in product.Categories.Reverse())
            if (tag.StartsWith("en:", StringComparison.Ordinal))
                yield return tag[3..].Replace('-', ' ');
        if (!string.IsNullOrWhiteSpace(product.GenericName))
            yield return product.GenericName;
        if (!string.IsNullOrWhiteSpace(product.ProductName))
            yield return product.ProductName;
    }

    private static string? Cleaned(string? name)
    {
        var plain = PantryPhotoReading.PlainText(name ?? "");
        if (plain.Length > MaxProductNameLength)
            plain = plain[..MaxProductNameLength].TrimEnd();
        return plain.Length == 0 ? null : plain;
    }
}
