using KungFood.Domain.Blobs;

namespace KungFood.Domain.RecipePhotos;

/// <summary>One stored copy of a photo: its longest edge as named in its address, its real size, its format and where its bytes are.</summary>
public sealed record PhotoVariant(
    int Edge,
    int Width,
    int Height,
    PhotoVariantFormat Format,
    BlobId Blob,
    long Bytes
)
{
    /// <summary>The fixed token the variant is asked for by, such as <c>640.avif</c>.</summary>
    public string Name => PhotoVariantName.BuildName(Edge, Format);
}
