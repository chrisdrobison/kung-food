using KungFood.Domain.Images;

namespace KungFood.Domain.RecipePhotos;

/// <summary>What a recipe's photo may be and which variants are made of it.</summary>
public static class RecipePhotoRules
{
    /// <summary>The most bytes a photo may have. Phone photos fit; a larger file is refused before it is read.</summary>
    public const int MaxBytes = 15 * 1024 * 1024;

    /// <summary>AVIF quality of every variant. Effort is the adapter's.</summary>
    public const int AvifQuality = 60;

    /// <summary>WebP quality of every variant.</summary>
    public const int WebPQuality = 75;

    /// <summary>The time one attempt at making the variants may take before the photo is failed. The slowest photo measured took about 10 seconds on one fast core.</summary>
    public static readonly TimeSpan VariantsBudget = TimeSpan.FromMinutes(10);

    /// <summary>The longest edge of the small picture the placeholder is made from.</summary>
    public const int PreviewEdge = 32;

    /// <summary>The longest edges, in pixels, a variant may be made at.</summary>
    public static readonly IReadOnlyList<int> Edges = [320, 640, 1280, 1920];

    public static bool IsAcceptedFormat(ImageFormat format) =>
        format is ImageFormat.Jpeg or ImageFormat.Png or ImageFormat.WebP or ImageFormat.Heic;

    public static string ContentTypeOf(ImageFormat format) =>
        format switch
        {
            ImageFormat.Jpeg => "image/jpeg",
            ImageFormat.Png => "image/png",
            ImageFormat.WebP => "image/webp",
            ImageFormat.Heic => "image/heic",
            _ => "application/octet-stream",
        };

    /// <summary>
    /// The edges to make for a picture whose upright longest side is <paramref name="longest"/> pixels: every edge smaller than the
    /// picture, then the smallest edge that covers it, made at the picture's own size so nothing is enlarged. A picture larger than
    /// every edge gets them all.
    /// </summary>
    public static IReadOnlyList<int> EdgesFor(int longest)
    {
        List<int> chosen = [.. Edges.Where(e => e < longest)];
        if (Edges.Where(e => e >= longest).Select(e => (int?)e).FirstOrDefault() is { } covering)
            chosen.Add(covering);
        return chosen;
    }
}
