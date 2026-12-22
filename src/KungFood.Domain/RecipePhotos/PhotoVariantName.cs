namespace KungFood.Domain.RecipePhotos;

/// <summary>The fixed tokens a variant is asked for by. A token names an edge and a format and never a blob.</summary>
public static class PhotoVariantName
{
    public static string BuildName(int edge, PhotoVariantFormat format) =>
        $"{edge}.{(format == PhotoVariantFormat.Avif ? "avif" : "webp")}";

    public static string GetContentType(PhotoVariantFormat format) =>
        format == PhotoVariantFormat.Avif ? "image/avif" : "image/webp";

    /// <summary>The edge and format a token names, or false when it is not a token the plan can produce.</summary>
    public static bool TryParse(string? token, out int edge, out PhotoVariantFormat format)
    {
        edge = 0;
        format = default;
        var parts = token?.Split('.');
        if (parts is not { Length: 2 })
            return false;

        if (parts[1] == "avif")
            format = PhotoVariantFormat.Avif;
        else if (parts[1] == "webp")
            format = PhotoVariantFormat.WebP;
        else
            return false;

        return parts[0].Length is >= 1 and <= 4
            && parts[0][0] != '0'
            && parts[0].All(char.IsAsciiDigit)
            && int.TryParse(parts[0], out edge)
            && RecipePhotoRules.Edges.Contains(edge);
    }
}
