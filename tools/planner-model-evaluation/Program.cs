using System.Text.Json;
using System.Text.Json.Serialization;
using KungFood.PlannerModelEvaluation;

if (Options.Parse(args, out var error) is not { } options)
{
    Console.Error.WriteLine(error);
    Console.Error.WriteLine(Options.Usage);
    return 2;
}

IReadOnlyList<WishCase> wishCases = options.Only == "explanations" ? [] : WishCaseFile.Load();
IReadOnlyList<ExplanationCase> explanationCases =
    options.Only == "wishes" ? [] : ExplanationCaseBuilder.Build();
if (options.Limit is { } limit)
{
    wishCases = [.. wishCases.Take(limit)];
    explanationCases = [.. explanationCases.Take(limit)];
}

Console.WriteLine(
    $"{(options.DryRun ? "DRY RUN, no model is called" : "REAL, BILLED MODEL CALLS")}: {wishCases.Count} wish and {explanationCases.Count} explanation calls, one at a time."
);
using var gateway = GatewayHost.Create(options);
var startedAt = DateTimeOffset.UtcNow;
var wishes = await WishRunner.RunAsync(gateway, wishCases);
var explanations = await ExplanationRunner.RunAsync(gateway, explanationCases);

var report = new RunReport(options.ModelConfig, options.DryRun, startedAt, wishes, explanations);
Directory.CreateDirectory(options.Out);
File.WriteAllText(
    Path.Combine(options.Out, "results.json"),
    JsonSerializer.Serialize(
        report,
        new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }
    )
);
var summary = MarkdownSummary.Of(report);
File.WriteAllText(Path.Combine(options.Out, "summary.md"), summary);
if (gateway.DryRun is { Schemas.Count: > 0 } dry)
    File.WriteAllText(
        Path.Combine(options.Out, "schemas.json"),
        JsonSerializer.Serialize(
            dry.Schemas.ToDictionary(s => s.Key, s => JsonDocument.Parse(s.Value).RootElement),
            new JsonSerializerOptions { WriteIndented = true }
        )
    );
Console.WriteLine(summary);
Console.WriteLine($"Written to {Path.GetFullPath(options.Out)}");
return 0;
