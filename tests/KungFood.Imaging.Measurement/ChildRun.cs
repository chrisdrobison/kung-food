using System.Diagnostics;
using KungFood.DataSources.Imaging;
using KungFood.Domain.Images;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Imaging.Measurement;

/// <summary>Measures one fixture in its own process: warm runs report median times, cold runs peak memory.</summary>
internal static class ChildRun
{
    public static async Task<MeasurementSample> RunAsync(
        string path,
        ImageVariantFormat format,
        int edge,
        int runs,
        bool warm
    )
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddKungFoodImaging();
        var processor = builder.Build().Services.GetRequiredService<IImageProcessor>();

        var input = await File.ReadAllBytesAsync(path);
        var request = new ImageVariantRequest(format, edge, 70);

        if (warm)
            await RunOnceAsync(processor, input, request);

        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        var process = Process.GetCurrentProcess();
        process.Refresh();
        var baseline = process.WorkingSet64;
        var peak = baseline;
        using var stop = new CancellationTokenSource();
        var sampler = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                process.Refresh();
                peak = Math.Max(peak, process.WorkingSet64);
                await Task.Delay(2);
            }
        });

        using var timings = new StageTimings();
        var samples =
            new List<(
                double Decode,
                double Transform,
                double Encode,
                double Total,
                long Bytes,
                long Allocated
            )>();
        for (var i = 0; i < runs; i++)
        {
            var allocated = GC.GetTotalAllocatedBytes(precise: true);
            var clock = Stopwatch.StartNew();
            var bytes = await RunOnceAsync(processor, input, request);
            clock.Stop();
            samples.Add(
                (
                    timings.Decode,
                    timings.Transform,
                    timings.Encode,
                    clock.Elapsed.TotalMilliseconds,
                    bytes,
                    GC.GetTotalAllocatedBytes(precise: true) - allocated
                )
            );
        }

        stop.Cancel();
        await sampler;
        process.Refresh();
        peak = Math.Max(peak, process.WorkingSet64);

        const double Mb = 1024.0 * 1024.0;
        return new MeasurementSample(
            ComputeMedian(samples.Select(s => s.Decode)),
            ComputeMedian(samples.Select(s => s.Transform)),
            ComputeMedian(samples.Select(s => s.Encode)),
            ComputeMedian(samples.Select(s => s.Total)),
            samples[0].Bytes,
            (peak - baseline) / Mb,
            samples.Average(s => s.Allocated) / Mb
        );
    }

    private static async Task<long> RunOnceAsync(
        IImageProcessor processor,
        byte[] input,
        ImageVariantRequest request
    )
    {
        var outcome = await processor.WriteVariantsAsync(input, [request]);
        if (outcome.IsRefused)
            throw new InvalidOperationException($"Refused: {outcome.Refusal}");

        return outcome.Value![0].Content.Length;
    }

    private static double ComputeMedian(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
