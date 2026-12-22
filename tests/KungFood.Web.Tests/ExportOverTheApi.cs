using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Export;
using KungFood.Application.Households;
using KungFood.Application.Recipes;
using KungFood.Web.Export;
using Microsoft.AspNetCore.Http;
using TUnit.Assertions.Enums;

namespace KungFood.Web.Tests;

/// <summary>
/// The export endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What an archive holds
/// is tested on Postgres, in KungFood.Integration.Tests/Export.
/// </summary>
public class ExportOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string RecipePath =
        $"/api/households/{Household}/recipes/{RecipeId}/export";
    private static readonly string HouseholdPath = $"/api/households/{Household}/export";

    private static EdgeOnlySite CreateSite()
    {
        var site = new EdgeOnlySite();
        site.AddMember(Sam, Household);
        return site;
    }

    private static string GetHeader(HttpResponseMessage response, string name) =>
        (
            response.Headers.TryGetValues(name, out var values)
                ? values
                : response.Content.Headers.GetValues(name)
        ).Single();

    /// <summary>Answers ExportHousehold by handing the writer the archive, as the handler does, while the request runs.</summary>
    private static void StubHouseholdExport(EdgeOnlySite site, HouseholdArchive archive) =>
        site
            .Bus.WhenInvokedMessageOf<ExportHousehold>(c =>
            {
                c.Write(archive, CancellationToken.None).GetAwaiter().GetResult();
                return c.Caller.HouseholdId == Household;
            })
            .RespondWith(Result.Ok());

    [Test]
    public async Task One_recipe_is_a_200_attachment_with_the_content_type_and_name_the_handler_gave()
    {
        using var site = CreateSite();
        var bytes = "{\"@type\":\"Recipe\"}"u8.ToArray();
        site.Bus.WhenInvokedMessageOf<ExportRecipe>(q =>
                q.Caller.HouseholdId == Household
                && q.Caller.AccountId == Sam
                && q.RecipeId == RecipeId
            )
            .RespondWith(
                Result.Ok(new ExportedRecipeFile("apple-pie.jsonld", "application/ld+json", bytes))
            );

        var response = await site.CreateClient(Sam).GetAsync(RecipePath);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/ld+json");
        await Assert
            .That(GetHeader(response, "Content-Disposition"))
            .IsEqualTo("attachment; filename=\"apple-pie.jsonld\"");
        await Assert.That(response.Headers.CacheControl!.NoStore).IsTrue();
        await Assert.That(GetHeader(response, "X-Content-Type-Options")).IsEqualTo("nosniff");
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(bytes, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_the_handler_does_not_find_is_a_404_no_such_recipe()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<ExportRecipe>()
            .RespondWith(Result.Fail<ExportedRecipeFile>(new NoSuchRecipe()));

        var response = await site.CreateClient(Sam).GetAsync(RecipePath);

        var problem = await AssertProblem(response, 404, "no-such-recipe");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo("There is no recipe with that id in this household.");
    }

    [Test]
    public async Task The_household_is_a_200_zip_attachment_written_as_the_archive_is_read_to_a_body_that_refuses_synchronous_writes()
    {
        using var site = CreateSite();
        var entries = new List<ArchiveEntry>
        {
            ArchiveEntry.FromBytes("README.txt", Day, "Read me."u8.ToArray()),
            ArchiveEntry.FromBytes("photos/pie.jpg", Day, [0xFF, 0xD8, 1, 2, 3], compress: false),
            ArchiveEntry.FromBytes("manifest.json", Day, "{}"u8.ToArray()),
        };
        StubHouseholdExport(
            site,
            new HouseholdArchive("kung-food-2026-12-09.zip", Enumerate(entries))
        );

        var response = await site.CreateClient(Sam).GetAsync(HouseholdPath);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/zip");
        await Assert
            .That(GetHeader(response, "Content-Disposition"))
            .IsEqualTo("attachment; filename=\"kung-food-2026-12-09.zip\"");
        await Assert.That(response.Headers.CacheControl!.NoStore).IsTrue();
        await Assert.That(GetHeader(response, "X-Content-Type-Options")).IsEqualTo("nosniff");
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        await Assert
            .That(zip.Entries.Select(e => e.FullName))
            .IsEquivalentTo(
                ["README.txt", "photos/pie.jpg", "manifest.json"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(ReadEntry(zip, "photos/pie.jpg"))
            .IsEquivalentTo(new byte[] { 0xFF, 0xD8, 1, 2, 3 });
    }

    [Test]
    public async Task The_zip_is_written_with_asynchronous_writes_only_to_a_body_that_cannot_seek()
    {
        var body = new AsyncOnlyStream();
        var http = new DefaultHttpContext { Response = { Body = body } };
        var big = new byte[100_000];
        new Random(7).NextBytes(big);
        var archive = new HouseholdArchive(
            "kung-food-2026-12-09.zip",
            Enumerate([
                ArchiveEntry.FromBytes("README.txt", Day, "Read me."u8.ToArray()),
                ArchiveEntry.FromBytes("photos/pie.jpg", Day, big, compress: false),
                ArchiveEntry.FromBytes("manifest.json", Day, "{}"u8.ToArray()),
            ])
        );

        await ZipArchiveResponseWriter.WriteAsync(http.Response, archive, CancellationToken.None);

        using var zip = new ZipArchive(new MemoryStream(body.Written));
        await Assert.That(zip.Entries.Count).IsEqualTo(3);
        await Assert.That(ReadEntry(zip, "photos/pie.jpg")).IsEquivalentTo(big);
    }

    [Test]
    public async Task A_household_the_handler_does_not_find_is_a_404_no_such_household()
    {
        using var site = CreateSite();
        site.Bus.WhenInvokedMessageOf<ExportHousehold>()
            .RespondWith(Result.Fail(new NoSuchHousehold()));

        var response = await site.CreateClient(Sam).GetAsync(HouseholdPath);

        await AssertProblem(response, 404, "no-such-household");
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_export_endpoint_refuses_a_signed_out_request(string path)
    {
        using var site = CreateSite();

        var response = await site.CreateClient().GetAsync(path);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_export_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_only_who_the_caller_is(
        string path
    )
    {
        using var site = CreateSite();

        var response = await site.CreateClient(Stranger).GetAsync(path);

        await AssertProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert
            .That(((Wolverine.Envelope)site.Bus.Invoked.Single()).Message)
            .IsTypeOf<ResolveCaller>();
    }

    public static IEnumerable<string> ListEndpoints() => [RecipePath, HouseholdPath];

    private static async IAsyncEnumerable<ArchiveEntry> Enumerate(IEnumerable<ArchiveEntry> entries)
    {
        foreach (var entry in entries)
            yield return entry;
        await Task.CompletedTask;
    }

    private static byte[] ReadEntry(ZipArchive zip, string name)
    {
        using var entry = zip.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        entry.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static async Task<JsonElement> AssertProblem(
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
