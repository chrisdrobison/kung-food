namespace KungFood.Imaging.Measurement;

/// <summary>What one child process measured for one fixture, format and size.</summary>
internal sealed record MeasurementSample(
    double DecodeMs,
    double TransformMs,
    double EncodeMs,
    double TotalMs,
    long OutputBytes,
    double PeakGrowthMb,
    double AllocatedMb
)
{
    public string ToLine() =>
        string.Join(
            ';',
            new[]
            {
                DecodeMs,
                TransformMs,
                EncodeMs,
                TotalMs,
                OutputBytes,
                PeakGrowthMb,
                AllocatedMb,
            }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
        );

    public static MeasurementSample Parse(string line)
    {
        var v = line.Split(';')
            .Select(p => double.Parse(p, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        return new MeasurementSample(v[0], v[1], v[2], v[3], (long)v[4], v[5], v[6]);
    }
}
