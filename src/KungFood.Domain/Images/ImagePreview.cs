namespace KungFood.Domain.Images;

/// <summary>A small upright copy of a picture as raw pixels: <paramref name="Rgb"/> holds three sRGB bytes per pixel, row by row, composited on white.</summary>
public sealed record ImagePreview(int Width, int Height, byte[] Rgb);
