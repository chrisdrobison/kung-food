using KungFood.Domain.Images;

namespace KungFood.Testing;

/// <summary>
/// Decoded pixels as 8-bit RGB, rows from the top, exactly as stored (no orientation applied). A contract compares pictures
/// through <see cref="ComputeColourGrid"/> so that a variant at another size, or after lossy coding, still matches its source.
/// </summary>
public sealed record Raster(int Width, int Height, byte[] Rgb, bool CarriesColourProfile = false)
{
    private const int GridSize = 4;

    /// <summary>The mean colour of each cell of a 4 by 4 grid over the picture: 48 numbers, row by row, red green blue.</summary>
    public double[] ComputeColourGrid()
    {
        var sums = new double[GridSize * GridSize * 3];
        var counts = new long[GridSize * GridSize];
        for (var y = 0; y < Height; y++)
        {
            var cellRow = y * GridSize / Height * GridSize;
            for (var x = 0; x < Width; x++)
            {
                var cell = cellRow + x * GridSize / Width;
                var at = (y * Width + x) * 3;
                sums[cell * 3] += Rgb[at];
                sums[cell * 3 + 1] += Rgb[at + 1];
                sums[cell * 3 + 2] += Rgb[at + 2];
                counts[cell]++;
            }
        }

        for (var i = 0; i < sums.Length; i++)
            sums[i] /= counts[i / 3];

        return sums;
    }

    /// <summary>A coarse copy no larger than <paramref name="maxEdge"/>, taking every n-th pixel. Enough to compare grids of a large picture quickly.</summary>
    public Raster CreateThumbnail(int maxEdge)
    {
        var step = Math.Max(1, (Math.Max(Width, Height) + maxEdge - 1) / maxEdge);
        var width = Width / step;
        var height = Height / step;
        var rgb = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
                Array.Copy(Rgb, (y * step * Width + x * step) * 3, rgb, (y * width + x) * 3, 3);
        }

        return new Raster(width, height, rgb, CarriesColourProfile);
    }

    /// <summary>The picture as a person sees it once <paramref name="orientation"/> is applied.</summary>
    public Raster ApplyOrientation(ImageOrientation orientation)
    {
        var transposes =
            orientation
            is ImageOrientation.LeftTop
                or ImageOrientation.RightTop
                or ImageOrientation.RightBottom
                or ImageOrientation.LeftBottom;
        var width = transposes ? Height : Width;
        var height = transposes ? Width : Height;
        var upright = new byte[Rgb.Length];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (sx, sy) = orientation switch
                {
                    ImageOrientation.TopLeft => (x, y),
                    ImageOrientation.TopRight => (Width - 1 - x, y),
                    ImageOrientation.BottomRight => (Width - 1 - x, Height - 1 - y),
                    ImageOrientation.BottomLeft => (x, Height - 1 - y),
                    ImageOrientation.LeftTop => (y, x),
                    ImageOrientation.RightTop => (y, Height - 1 - x),
                    ImageOrientation.RightBottom => (Width - 1 - y, Height - 1 - x),
                    _ => (Width - 1 - y, x),
                };
                Array.Copy(Rgb, (sy * Width + sx) * 3, upright, (y * width + x) * 3, 3);
            }
        }

        return new Raster(width, height, upright, CarriesColourProfile);
    }

    /// <summary>The largest difference, in levels of any one channel, between the two grids.</summary>
    public static double MeasureDistance(double[] left, double[] right) =>
        left.Zip(right, (a, b) => Math.Abs(a - b)).Max();
}
