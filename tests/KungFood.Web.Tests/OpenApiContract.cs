using System.Text.Json;
using System.Text.Json.Nodes;

namespace KungFood.Web.Tests;

/// <summary>Checks the served OpenAPI document matches the committed one.</summary>
public class OpenApiContract
{
    private static readonly string GoldenFile = Path.Combine(
        FindRoot(),
        "src",
        "web",
        "openapi.json"
    );

    [Test]
    public async Task The_served_document_matches_the_committed_one()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();
        var served = Canonicalize(
            JsonNode.Parse(await client.GetStringAsync("/openapi/v1.json"))!.AsObject()
        );

        if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
        {
            await File.WriteAllTextAsync(GoldenFile, served);
            throw new InvalidOperationException(
                $"Rewrote {GoldenFile}. Read the diff, then run again without UPDATE_GOLDEN."
            );
        }

        await Assert
            .That(File.Exists(GoldenFile))
            .IsTrue()
            .Because($"{GoldenFile} is missing; run with UPDATE_GOLDEN=1 and read the diff.");
        await Assert
            .That(served)
            .IsEqualTo(await File.ReadAllTextAsync(GoldenFile))
            .Because(
                "the API changed; run with UPDATE_GOLDEN=1, read the diff and commit src/web/openapi.json."
            );
    }

    private static string Canonicalize(JsonObject document) =>
        document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
}
