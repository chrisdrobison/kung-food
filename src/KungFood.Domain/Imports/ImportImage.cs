using KungFood.Domain.Blobs;
using KungFood.Domain.Images;

namespace KungFood.Domain.Imports;

/// <summary>The copy of a web page's photo, served from the household's blob store only.</summary>
/// <param name="Original">The fetched bytes as they came; set only when the state is kept.</param>
/// <param name="Preview">A small WebP for the review screen; set only when the state is kept.</param>
/// <param name="Width">The width in pixels once the picture is upright.</param>
/// <param name="Height">The height in pixels once the picture is upright.</param>
public sealed record ImportImage(
    ImportImageState State,
    ImportImageFailure? Failure = null,
    BlobId? Original = null,
    BlobId? Preview = null,
    ImageFormat? Format = null,
    int Width = 0,
    int Height = 0
)
{
    public static ImportImage Fetching { get; } = new(ImportImageState.Fetching);

    public static ImportImage Failed(ImportImageFailure failure) =>
        new(ImportImageState.Failed, failure);

    public static ImportImage Kept(
        BlobId original,
        BlobId preview,
        ImageFormat format,
        int width,
        int height
    ) => new(ImportImageState.Kept, null, original, preview, format, width, height);

    /// <summary>Every blob the copy holds.</summary>
    public IReadOnlyList<BlobId> Blobs => [.. new[] { Original, Preview }.OfType<BlobId>()];
}
