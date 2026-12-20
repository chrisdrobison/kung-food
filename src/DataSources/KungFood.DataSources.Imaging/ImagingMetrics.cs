using System.Diagnostics.Metrics;

namespace KungFood.DataSources.Imaging;

/// <summary>Stage timings of <c>WriteVariantsAsync</c>, in milliseconds, so a host can export them and a measurement can read them.</summary>
public static class ImagingMetrics
{
    public const string MeterName = "KungFood.Imaging";
    public const string DecodeDuration = "kungfood.imaging.decode.duration";
    public const string TransformDuration = "kungfood.imaging.transform.duration";
    public const string EncodeDuration = "kungfood.imaging.encode.duration";

    private static readonly Meter Meter = new(MeterName);

    internal static readonly Histogram<double> Decode = Meter.CreateHistogram<double>(
        DecodeDuration,
        "ms",
        "Decoding the input, at reduced size where the format allows"
    );

    internal static readonly Histogram<double> Transform = Meter.CreateHistogram<double>(
        TransformDuration,
        "ms",
        "Turning the picture upright, resizing it and converting it to sRGB"
    );

    internal static readonly Histogram<double> Encode = Meter.CreateHistogram<double>(
        EncodeDuration,
        "ms",
        "Encoding the variant"
    );
}
