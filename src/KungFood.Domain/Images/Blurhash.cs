using System.Text;

namespace KungFood.Domain.Images;

/// <summary>
/// Writes a blurhash (https://blurha.sh), a short text that stands for a blurred copy of a picture, so a page can paint
/// something before the picture arrives. Written from the published algorithm; the web app has the matching reader.
/// </summary>
public static class Blurhash
{
    private const string Alphabet =
        "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz#$%*+,-.:;=?@[]^_{|}~";

    /// <summary>The hash of the preview, using more horizontal components for a wide picture and more vertical ones for a tall one.</summary>
    public static string EncodeAutoComponents(ImagePreview preview)
    {
        var wide = preview.Width >= preview.Height;
        return Encode(preview, wide ? 4 : 3, wide ? 3 : 4);
    }

    public static string Encode(ImagePreview preview, int componentsX, int componentsY)
    {
        if (componentsX is < 1 or > 9 || componentsY is < 1 or > 9)
            throw new ArgumentOutOfRangeException(
                nameof(componentsX),
                "Components go from 1 to 9."
            );
        if (preview.Rgb.Length != preview.Width * preview.Height * 3)
            throw new ArgumentException("The pixels do not fit the size.", nameof(preview));

        var factors = new double[componentsX * componentsY][];
        for (var y = 0; y < componentsY; y++)
        for (var x = 0; x < componentsX; x++)
            factors[y * componentsX + x] = ComputeFactor(preview, x, y);

        var hash = new StringBuilder();
        Append(hash, (componentsX - 1) + (componentsY - 1) * 9, 1);

        var maximum = 1.0;
        if (factors.Length > 1)
        {
            var actual = factors.Skip(1).SelectMany(f => f).Max(Math.Abs);
            var quantised = Math.Clamp((int)Math.Floor(actual * 166 - 0.5), 0, 82);
            maximum = (quantised + 1) / 166.0;
            Append(hash, quantised, 1);
        }
        else
            Append(hash, 0, 1);

        var dc = factors[0];
        Append(hash, (ToSrgb(dc[0]) << 16) + (ToSrgb(dc[1]) << 8) + ToSrgb(dc[2]), 4);
        foreach (var ac in factors.Skip(1))
            Append(
                hash,
                Quantise(ac[0], maximum) * 361
                    + Quantise(ac[1], maximum) * 19
                    + Quantise(ac[2], maximum),
                2
            );

        return hash.ToString();
    }

    private static double[] ComputeFactor(ImagePreview preview, int xComponent, int yComponent)
    {
        double r = 0,
            g = 0,
            b = 0;
        for (var y = 0; y < preview.Height; y++)
        for (var x = 0; x < preview.Width; x++)
        {
            var basis =
                Math.Cos(Math.PI * xComponent * x / preview.Width)
                * Math.Cos(Math.PI * yComponent * y / preview.Height);
            var at = (y * preview.Width + x) * 3;
            r += basis * ToLinear(preview.Rgb[at]);
            g += basis * ToLinear(preview.Rgb[at + 1]);
            b += basis * ToLinear(preview.Rgb[at + 2]);
        }

        var scale =
            (xComponent == 0 && yComponent == 0 ? 1.0 : 2.0) / (preview.Width * preview.Height);
        return [r * scale, g * scale, b * scale];
    }

    private static int Quantise(double value, double maximum) =>
        Math.Clamp(
            (int)Math.Floor(Math.CopySign(Math.Sqrt(Math.Abs(value / maximum)), value) * 9 + 9.5),
            0,
            18
        );

    private static double ToLinear(byte value)
    {
        var v = value / 255.0;
        return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    private static int ToSrgb(double value)
    {
        var v = Math.Clamp(value, 0, 1);
        return v <= 0.0031308
            ? (int)(v * 12.92 * 255 + 0.5)
            : (int)((1.055 * Math.Pow(v, 1 / 2.4) - 0.055) * 255 + 0.5);
    }

    private static void Append(StringBuilder hash, int value, int length)
    {
        for (var i = 1; i <= length; i++)
        {
            var digit = value / (int)Math.Pow(83, length - i) % 83;
            hash.Append(Alphabet[digit]);
        }
    }
}
