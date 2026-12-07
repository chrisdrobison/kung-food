namespace KungFood.DataSources.Imaging;

/// <summary>The limits and effort of image processing, bound from the <c>ImageProcessing</c> section.</summary>
public sealed class ImageProcessingOptions
{
    public const string Section = "ImageProcessing";

    /// <summary>The most bytes read from one input. A larger input is refused before any of it is parsed.</summary>
    public long MaxInputBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>The most pixels one picture may declare. Read from the header, so a larger one is refused before pixels are allocated.</summary>
    public long MaxPixels { get; init; } = 100_000_000;

    /// <summary>The longest side one picture may declare, in pixels.</summary>
    public int MaxEdge { get; init; } = 20_000;

    /// <summary>The most memory the decoder, resizer and encoder may hold at once for one call, as the library counts it.</summary>
    public long MaxLiveBytes { get; init; } = 1536L * 1024 * 1024;

    /// <summary>AVIF encoder effort, 0 (fastest, largest) to 9 (slowest, smallest). Effort 3 is about half the time of 4 for 2% more bytes.</summary>
    public int AvifEffort { get; init; } = 3;

    /// <summary>The threads one call may use for resizing and encoding. One keeps a background worker from taking the whole machine.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    /// <summary>WebP encoder effort, 0 (fastest, largest) to 9 (slowest, smallest).</summary>
    public int WebPEffort { get; init; } = 4;
}
