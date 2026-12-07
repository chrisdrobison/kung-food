using KungFood.Testing;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Metadata;

namespace KungFood.Imaging.Tests;

/// <summary>Decodes pictures for the assertions, with the library's own decoders and none of the adapter's orientation or colour handling.</summary>
internal static class MeziantouDecoder
{
    public static Raster Decode(byte[] encoded)
    {
        using var image = Image.Load<Rgb24>(encoded);
        var rgb = new byte[image.Width * image.Height * 3];
        var state = (Rgb: rgb, Width: image.Width);

        image
            .Frames[0]
            .ProcessPixelRows(state, static (pixels, state) =>
            {
                for (var y = 0; y < pixels.Height; y++)
                {
                    var row = pixels.GetRowSpan(y);
                    for (var x = 0; x < row.Length; x++)
                    {
                        var at = (y * state.Width + x) * 3;
                        state.Rgb[at] = row[x].R;
                        state.Rgb[at + 1] = row[x].G;
                        state.Rgb[at + 2] = row[x].B;
                    }
                }
            });

        return new Raster(image.Width, image.Height, rgb, image.Metadata.IccProfile is not null);
    }
}
