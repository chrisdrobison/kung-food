namespace KungFood.Domain.Images;

/// <summary>An upright copy to make: its format, the longest edge in pixels (never enlarged) and the quality from 1 (smallest) to 100 (best).</summary>
public sealed record ImageVariantRequest(ImageVariantFormat Format, int MaxEdge, int Quality)
{
    public int MaxEdge { get; } =
        MaxEdge > 0
            ? MaxEdge
            : throw new ArgumentOutOfRangeException(nameof(MaxEdge), "The edge must be positive.");

    public int Quality { get; } =
        Quality is >= 1 and <= 100
            ? Quality
            : throw new ArgumentOutOfRangeException(
                nameof(Quality),
                "The quality must be 1 to 100."
            );
}
