using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Pantry;

/// <summary>What asking a product database about a barcode came to.</summary>
public sealed record ProductLookupOutcome
{
    private ProductLookupOutcome(ProductLookupKind kind, ScannedProduct? product)
    {
        Kind = kind;
        Product = product;
    }

    public ProductLookupKind Kind { get; }

    [MemberNotNullWhen(true, nameof(Product))]
    public bool IsFound => Kind == ProductLookupKind.Found;

    public ScannedProduct? Product { get; }

    public static ProductLookupOutcome Found(ScannedProduct product) =>
        new(ProductLookupKind.Found, product);

    public static ProductLookupOutcome NotFound { get; } = new(ProductLookupKind.NotFound, null);

    public static ProductLookupOutcome Unavailable { get; } =
        new(ProductLookupKind.Unavailable, null);
}
