namespace KungFood.Contracts;

/// <summary>One size a photo is available at, in both AVIF and WebP.</summary>
/// <param name="Edge">The longest edge the size is named by; the image is at <c>photo/{edge}.avif</c> and <c>photo/{edge}.webp</c>.</param>
/// <param name="Width">The width of the image in pixels, for a <c>w</c> descriptor.</param>
/// <param name="Height">The height of the image in pixels.</param>
public sealed record PhotoVariantDetail(int Edge, int Width, int Height);
