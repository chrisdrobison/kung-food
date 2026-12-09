using KungFood.Domain.Images;

namespace KungFood.Repositories;

/// <summary>
/// Reads photos from phones and websites and makes upright, resized AVIF and WebP copies of them. It works on bytes it is
/// handed, so it never knows a household. Every call enforces its limits before decoding pixels; a file it will not
/// process comes back as a refusal, never an exception.
/// </summary>
public interface IImageProcessor
{
    /// <summary>
    /// What the header of the image says, without decoding pixels. A file damaged after its header still has facts;
    /// <see cref="WriteVariantAsync"/> is what finds that out.
    /// </summary>
    Task<ImageOutcome<ImageFacts>> ReadFactsAsync(
        Stream image,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// An upright copy of the image no longer than <paramref name="maxEdge"/> on its longest side, never enlarged, as raw sRGB pixels
    /// composited on white. For a placeholder, not for display.
    /// </summary>
    Task<ImageOutcome<ImagePreview>> ReadPreviewAsync(
        Stream image,
        int maxEdge,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Writes an upright copy of the image to <paramref name="destination"/>, no longer than the request's maximum edge on its
    /// longest side and never enlarged, in sRGB with no metadata. Returns the facts of what was written. Nothing is written
    /// when the image is refused.
    /// </summary>
    Task<ImageOutcome<ImageFacts>> WriteVariantAsync(
        Stream image,
        Stream destination,
        ImageVariantRequest request,
        CancellationToken cancellationToken = default
    );
}
