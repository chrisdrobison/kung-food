using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using KungFood.Domain.Images;
using KungFood.Imaging.Measurement;

// Child: --child <path> <avif|webp> <edge> <runs> <warm|cold>. Parent: [--runs n] [--output file.md] [--extra path]...
if (args.Length > 0 && args[0] == "--child")
{
    var format = args[2] == "avif" ? ImageVariantFormat.Avif : ImageVariantFormat.WebP;
    var sample = await ChildRun.RunAsync(
        args[1],
        format,
        int.Parse(args[3]),
        int.Parse(args[4]),
        args[5] == "warm"
    );
    Console.WriteLine(sample.ToLine());
    return;
}

var runs = 3;
string? output = null;
var extra = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--runs":
            runs = int.Parse(args[++i]);
            break;
        case "--output":
            output = args[++i];
            break;
        case "--extra":
            extra.Add(args[++i]);
            break;
    }
}

var fixtures = FixtureFolder.Find();
var files = new[]
{
    "photo-12mp.jpg",
    "rotated-6-12mp.jpg",
    "portrait-24mp.jpg",
    "heic-12mp.heic",
    "heic-portrait-rotated.heic",
    "wide-gamut-p3.jpg",
}
    .Select(name => Path.Combine(fixtures, name))
    .Concat(extra)
    .ToArray();
int[] edges = [320, 640, 1280, 1920];

var table = new StringBuilder();
table.AppendLine(
    "| Input | Variant | Edge | Decode ms | Orient, resize, sRGB ms | Encode ms | Total ms | Bytes | Peak memory above start MB | Allocated MB |"
);
table.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|");

foreach (var file in files)
{
    foreach (var format in new[] { "avif", "webp" })
    {
        foreach (var edge in edges)
        {
            var timed = RunChild(file, format, edge, runs, "warm");
            var cold = RunChild(file, format, edge, 1, "cold");
            var sample = timed with { PeakGrowthMb = cold.PeakGrowthMb };
            table.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"| {Path.GetFileName(file)} | {(format == "avif" ? "AVIF" : "WebP")} | {edge} | {sample.DecodeMs:F0} | {sample.TransformMs:F0} | {sample.EncodeMs:F0} | {sample.TotalMs:F0} | {sample.OutputBytes:N0} | {sample.PeakGrowthMb:F0} | {sample.AllocatedMb:F0} |"
                )
            );
            Console.Error.WriteLine($"{Path.GetFileName(file)} {format} {edge} done");
        }
    }
}

var report = new StringBuilder();
report.AppendLine(
    $"Runtime {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical cores, {RuntimeInformation.OSDescription}. Times are the median of {runs} runs after one warm-up run; peak memory is the first, cold run of a fresh process (working set above its starting point). One worker."
);
report.AppendLine();
report.Append(table);

Console.WriteLine(report);
if (output is not null)
    await File.WriteAllTextAsync(output, report.ToString());

static MeasurementSample RunChild(string file, string format, int edge, int runs, string mode)
{
    var dll = typeof(MeasurementSample).Assembly.Location;
    var host = Environment.ProcessPath!;
    var start = new ProcessStartInfo(host) { RedirectStandardOutput = true };
    if (Path.GetFileNameWithoutExtension(host) == "dotnet")
        start.ArgumentList.Add(dll);
    foreach (
        var arg in new[]
        {
            "--child",
            file,
            format,
            edge.ToString(CultureInfo.InvariantCulture),
            runs.ToString(CultureInfo.InvariantCulture),
            mode,
        }
    )
        start.ArgumentList.Add(arg);

    using var child = Process.Start(start)!;
    var line = child.StandardOutput.ReadToEnd().Trim();
    child.WaitForExit();
    return child.ExitCode == 0
        ? MeasurementSample.Parse(line)
        : throw new InvalidOperationException(
            $"{file} {format} {edge} failed with {child.ExitCode}"
        );
}
