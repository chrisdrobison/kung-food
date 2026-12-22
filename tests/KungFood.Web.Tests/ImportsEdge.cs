using System.Net.Http.Json;
using System.Text.Json;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;

namespace KungFood.Web.Tests;

/// <summary>What the import tests over the API share: a household with one member, and imports to stub as the bus's answers.</summary>
internal static class ImportsEdge
{
    public static readonly Guid Household = Guid.NewGuid();
    public static readonly Guid Sam = Guid.NewGuid();
    public static readonly Guid Stranger = Guid.NewGuid();
    public static readonly Guid ImportId = Guid.NewGuid();
    public static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    public static readonly string Root = $"/api/households/{Household}/imports";
    public static readonly Uri Page = new("https://recipes.example/pie");

    public static readonly ExtractedRecipe Pie = new()
    {
        Title = "Apple Pie",
        Ingredients = ["1 1/3 cups flour, sifted", "2-3 apples", "???"],
        StepSections = [new(null, ["Bake."])],
        PrepTime = TimeSpan.FromMinutes(15),
        Method = ExtractionSource.JsonLd,
    };

    public static EdgeOnlySite Site()
    {
        var site = new EdgeOnlySite();
        site.Member(Sam, Household);
        return site;
    }

    public static Import Queued() => new(ImportId, Page, ImportStatus.Queued, Sam, Day, null, null);

    public static ImportSnapshot Snapshot(
        Uri? finalUrl = null,
        string contentType = "text/html",
        string? charset = null
    ) => new(new BlobId(Guid.NewGuid()), finalUrl, Day, "ab", contentType, 3, charset);

    public static Import Drafted(ImportDraft draft) =>
        new(ImportId, Page, ImportStatus.Drafted, Sam, Day, null, Snapshot(Page), draft);

    public static async Task<JsonElement> ReadAsync(Import import)
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<Application.Imports.GetImport>(q => q.ImportId == import.Id)
            .RespondWith(FluentResults.Result.Ok(import));

        var response = await site.Client(Sam).GetAsync($"{Root}/{import.Id}");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> AssertProblem(
        HttpResponseMessage response,
        int status,
        string slug
    )
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
        return problem;
    }
}
