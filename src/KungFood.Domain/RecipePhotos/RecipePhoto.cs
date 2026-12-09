using KungFood.Domain.Blobs;
using KungFood.Domain.Images;

namespace KungFood.Domain.RecipePhotos;

/// <summary>
/// A recipe's one photo. It is kept beside the recipe and is not part of any version of it: restoring a version leaves it, and
/// replacing it makes no version. <paramref name="Width"/> and <paramref name="Height"/> are the pixels a person sees once the
/// picture is upright. <paramref name="Placeholder"/> is a blurhash of the picture, null until the variants are made.
/// </summary>
public sealed record RecipePhoto(
    Guid Id,
    Guid RecipeId,
    BlobId Original,
    ImageFormat Format,
    int Width,
    int Height,
    RecipePhotoState State,
    Guid AddedBy,
    DateTimeOffset AddedAt,
    string? Placeholder = null,
    IReadOnlyList<PhotoVariant>? Variants = null,
    RecipePhotoFailure? Failure = null
)
{
    public IReadOnlyList<PhotoVariant> Variants { get; init; } = Variants ?? [];

    /// <summary>Every blob the photo holds: the original and each variant.</summary>
    public IReadOnlyList<BlobId> Blobs => [Original, .. Variants.Select(v => v.Blob)];
}
