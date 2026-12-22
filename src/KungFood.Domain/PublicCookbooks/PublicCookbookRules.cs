using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Text;

namespace KungFood.Domain.PublicCookbooks;

/// <summary>The address of a cookbook's public page and what it shows of a photo.</summary>
public static class PublicCookbookRules
{
    /// <summary>The longest edge of the picture a link preview is given.</summary>
    public const int PreviewEdgeMax = 1280;

    public static string GenerateToken() => UrlSafeToken.Generate();

    public static bool IsToken(string? text) => UrlSafeToken.IsToken(text);

    public static string BuildCookbookPath(string token) => $"/c/{token}";

    public static string BuildRecipePath(string token, Guid recipeId) => $"/c/{token}/{recipeId}";

    /// <summary>The address of a variant. The photo's id only varies the address, so a replaced photo is not taken from a cache.</summary>
    public static string BuildPhotoPath(
        string token,
        Guid recipeId,
        RecipePhoto photo,
        PhotoVariant variant
    ) => $"/c/{token}/{recipeId}/photo/{variant.Name}?v={photo.Id:N}";

    /// <summary>The WebP variant with the largest edge of at most <see cref="PreviewEdgeMax"/>, or the smallest there is. Null with no WebP variant.</summary>
    public static PhotoVariant? FindPreviewVariant(RecipePhoto? photo)
    {
        var webp = photo?.Variants.Where(v => v.Format == PhotoVariantFormat.WebP).ToList();
        if (webp is not { Count: > 0 })
            return null;

        return webp.Where(v => v.Edge <= PreviewEdgeMax).MaxBy(v => v.Edge)
            ?? webp.MinBy(v => v.Edge);
    }
}
