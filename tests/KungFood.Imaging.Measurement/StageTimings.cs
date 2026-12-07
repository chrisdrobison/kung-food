using System.Diagnostics.Metrics;
using KungFood.DataSources.Imaging;

namespace KungFood.Imaging.Measurement;

/// <summary>Collects the stage durations the adapter publishes, so a run can be broken into decode, transform and encode.</summary>
internal sealed class StageTimings : IDisposable
{
    private readonly MeterListener _listener = new();
    private readonly Dictionary<string, double> _last = [];

    public StageTimings()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == ImagingMetrics.MeterName)
                listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<double>(
            (instrument, value, _, _) =>
            {
                lock (_last)
                    _last[instrument.Name] = value;
            }
        );
        _listener.Start();
    }

    public double Decode => Read(ImagingMetrics.DecodeDuration);

    public double Transform => Read(ImagingMetrics.TransformDuration);

    public double Encode => Read(ImagingMetrics.EncodeDuration);

    private double Read(string name)
    {
        lock (_last)
            return _last.GetValueOrDefault(name);
    }

    public void Dispose() => _listener.Dispose();
}
