using KungFood.Domain.Images;

namespace KungFood.Repositories;

/// <summary>
/// Reads photos from phones and websites and makes upright, resized AVIF, WebP and JPEG copies of them. It works on bytes it is
/// handed, so it never knows a household. Every call enforces its limits before decoding pixels; a file it will not
/// process comes back as a refusal, never an exception.
/// </summary>
public interface IImageProcessor
{
    /// <summary>
    /// What the header of the image says, without decoding pixels. A file damaged after its header still has facts;
    /// <see cref="WriteVariantsAsync"/> is what finds that out.
    /// </summary>
    ImageOutcome<ImageFacts> ReadFacts(ReadOnlySpan<byte> image);

    /// <summary>
    /// An upright copy of the image no longer than <paramref name="maxEdge"/> on its longest side, never enlarged, as raw sRGB pixels
    /// composited on white. For a placeholder, not for display.
    /// </summary>
    ImageOutcome<ImagePreview> ReadPreview(
        ReadOnlySpan<byte> image,
        int maxEdge,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Encodes one upright copy of the image for each request, in the order asked, from a single decode. Each is no longer
    /// than its request's maximum edge on its longest side and never enlarged, in sRGB with no metadata. Nothing is
    /// returned when the image is refused.
    /// </summary>
    Task<ImageOutcome<IReadOnlyList<ImageVariant>>> WriteVariantsAsync(
        ReadOnlyMemory<byte> image,
        IReadOnlyList<ImageVariantRequest> requests,
        CancellationToken cancellationToken = default
    );
}
