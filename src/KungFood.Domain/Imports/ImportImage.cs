using KungFood.Domain.Blobs;
using KungFood.Domain.Images;

namespace KungFood.Domain.Imports;

/// <summary>
/// The copy of the photo a web page gave, kept beside the import and apart from its page snapshot. The page's own address is never
/// shown: the photo is served from the household's blob store only. <paramref name="Width"/> and <paramref name="Height"/> are the
/// pixels a person sees once the picture is upright. <paramref name="Original"/> holds the fetched bytes as they came and
/// <paramref name="Preview"/> a small WebP of them for the review screen; both are set only when the state is kept.
/// </summary>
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
