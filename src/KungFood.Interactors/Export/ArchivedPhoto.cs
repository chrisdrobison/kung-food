using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.Storage;
using KungFood.Repositories;

namespace KungFood.Interactors.Export;

/// <summary>The best copy kept of a recipe's photo, bytes unchanged, and the extension its file gets.</summary>
internal sealed record ArchivedPhoto(byte[] Content, string Extension)
{
    /// <summary>
    /// The original when the blob store still has it, else the largest sized copy (a bigger edge first, WebP before AVIF). Null when the photo
    /// is not ready or no copy can be read.
    /// </summary>
    public static async Task<ArchivedPhoto?> ReadAsync(
        HouseholdFiles blobs,
        Guid householdId,
        RecipePhoto photo,
        CancellationToken cancellationToken
    )
    {
        if (photo.State != RecipePhotoState.Ready)
            return null;

        if (await blobs.ReadAsync(householdId, photo.Original, cancellationToken) is { } original)
            return new ArchivedPhoto(
                original.Content,
                GetExtension(original.ContentType) ?? GetExtension(photo.Format)
            );

        foreach (
            var variant in photo
                .Variants.OrderByDescending(v => v.Edge)
                .ThenByDescending(v => v.Format == PhotoVariantFormat.WebP)
        )
        {
            if (await blobs.ReadAsync(householdId, variant.Blob, cancellationToken) is { } copy)
                return new ArchivedPhoto(
                    copy.Content,
                    GetExtension(copy.ContentType)
                        ?? (variant.Format == PhotoVariantFormat.Avif ? "avif" : "webp")
                );
        }
        return null;
    }

    private static string? GetExtension(string? contentType) =>
        contentType?.Split(';')[0].Trim().ToLowerInvariant() switch
        {
            "image/jpeg" => "jpg",
            "image/png" => "png",
            "image/webp" => "webp",
            "image/avif" => "avif",
            "image/heic" or "image/heif" => "heic",
            "image/gif" => "gif",
            _ => null,
        };

    private static string GetExtension(ImageFormat format) =>
        format switch
        {
            ImageFormat.Jpeg => "jpg",
            ImageFormat.Png => "png",
            ImageFormat.Gif => "gif",
            ImageFormat.WebP => "webp",
            ImageFormat.Avif => "avif",
            _ => "heic",
        };
}
