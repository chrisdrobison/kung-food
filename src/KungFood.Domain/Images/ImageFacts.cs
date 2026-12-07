namespace KungFood.Domain.Images;

/// <summary>What the header of an image says. <paramref name="Width"/> and <paramref name="Height"/> are the stored pixels, before <paramref name="Orientation"/> is applied.</summary>
public sealed record ImageFacts(
    ImageFormat Format,
    int Width,
    int Height,
    ImageOrientation Orientation
)
{
    private bool Transposes =>
        Orientation
            is ImageOrientation.LeftTop
                or ImageOrientation.RightTop
                or ImageOrientation.RightBottom
                or ImageOrientation.LeftBottom;

    /// <summary>The width a person sees once the picture is upright.</summary>
    public int DisplayWidth => Transposes ? Height : Width;

    /// <summary>The height a person sees once the picture is upright.</summary>
    public int DisplayHeight => Transposes ? Width : Height;
}
