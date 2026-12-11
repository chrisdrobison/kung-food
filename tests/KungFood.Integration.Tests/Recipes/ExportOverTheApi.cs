using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Recipes;

public class ExportOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_household_downloads_as_a_zip_from_real_Postgres_and_the_blob_store_with_the_photo_unchanged()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var recipeId = await CreateRecipe(browser, household, "Lentil soup");
        await Update(browser, household, recipeId, "Lentil soup with lemon");
        var photoBytes = ImageFixtures.Read("portrait-1536.jpg");
        await browser.Put(
            $"/api/households/{household}/recipes/{recipeId}/photo",
            Upload(photoBytes, "portrait-1536.jpg")
        );
        await WaitUntilSettled(browser, household, recipeId);
        var cookbook = await browser.Post(
            $"/api/households/{household}/cookbooks",
            new { name = "Soups" }
        );
        var cookbookId = (await cookbook.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        await browser.Put(
            $"/api/households/{household}/cookbooks/{cookbookId}/recipes/{recipeId}",
            null
        );

        var response = await browser.Get($"/api/households/{household}/export");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/zip");
        await Assert
            .That(response.Content.Headers.ContentDisposition?.FileName?.Trim('"'))
            .Matches(@"^kung-food-\d{4}-\d{2}-\d{2}\.zip$");
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        var names = zip.Entries.Select(e => e.FullName).ToList();
        await Assert.That(names[0]).IsEqualTo("README.txt");
        await Assert.That(names[^1]).IsEqualTo("manifest.json");
        await Assert.That(names.Count(n => n.StartsWith("recipes/"))).IsEqualTo(1);
        await Assert.That(names.Count(n => n.StartsWith("versions/"))).IsEqualTo(2);
        var photo = zip.Entries.Single(e => e.FullName.StartsWith("photos/"));
        await Assert.That(photo.FullName).EndsWith(".jpg");
        await Assert.That(Read(photo)).IsEquivalentTo(photoBytes);
        using var manifest = JsonDocument.Parse(Read(zip.GetEntry("manifest.json")!));
        var counts = manifest.RootElement.GetProperty("counts");
        await Assert.That(counts.GetProperty("recipes").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("versions").GetInt32()).IsEqualTo(2);
        await Assert.That(counts.GetProperty("photos").GetInt32()).IsEqualTo(1);
        await Assert.That(counts.GetProperty("cookbooks").GetInt32()).IsEqualTo(1);
        using var cookbooks = JsonDocument.Parse(Read(zip.GetEntry("cookbooks.json")!));
        await Assert
            .That(
                cookbooks
                    .RootElement.GetProperty("cookbooks")[0]
                    .GetProperty("recipes")[0]
                    .GetProperty("title")
                    .GetString()
            )
            .IsEqualTo("Lentil soup with lemon");
        using var first = JsonDocument.Parse(
            Read(zip.Entries.Single(e => e.FullName.EndsWith("/1.json")))
        );
        await Assert.That(first.RootElement.GetProperty("savedBy").GetString()).IsEqualTo("Sam");
    }

    [Test]
    public async Task One_recipe_downloads_as_JSON_LD_and_another_household_and_a_signed_out_request_are_refused()
    {
        using var owner = NewBrowser();
        using var other = NewBrowser();
        using var signedOut = NewBrowser();
        await Register(owner, "Ola");
        await Register(other, "Ben");
        var household = await HouseholdOf(owner);
        var recipeId = await CreateRecipe(owner, household, "Lentil soup");
        var path = $"/api/households/{household}/recipes/{recipeId}/export";

        var mine = await owner.Get(path);
        var theirs = await other.Get(path);
        var theirArchive = await other.Get($"/api/households/{household}/export");
        var anonymous = await signedOut.Get(path);

        await Assert.That(mine.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(mine.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/ld+json");
        await Assert
            .That(mine.Content.Headers.ContentDisposition?.FileName?.Trim('"'))
            .IsEqualTo("lentil-soup.jsonld");
        var json = await mine.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(json.GetProperty("name").GetString()).IsEqualTo("Lentil soup");
        await Assert.That(theirs.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(theirArchive.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(anonymous.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static MultipartFormDataContent Upload(byte[] bytes, string fileName)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task Update(Browser browser, Guid household, Guid recipeId, string title)
    {
        var updated = await browser.Put(
            $"/api/households/{household}/recipes/{recipeId}",
            new
            {
                version = 1,
                title,
                ingredientGroups = Array.Empty<object>(),
                stepGroups = Array.Empty<object>(),
            }
        );
        await Assert.That(updated.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    private static async Task WaitUntilSettled(Browser browser, Guid household, Guid recipeId)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(180);
        while (true)
        {
            var recipe = await (
                await browser.Get($"/api/households/{household}/recipes/{recipeId}")
            ).Content.ReadFromJsonAsync<JsonElement>();
            if (
                recipe.TryGetProperty("photo", out var photo)
                && photo.GetProperty("state").GetString() != "Processing"
            )
                return;
            if (DateTimeOffset.UtcNow > until)
                throw new TimeoutException("The photo was still processing after 180 seconds.");
            await Task.Delay(500);
        }
    }

    private static async Task<Guid> CreateRecipe(Browser browser, Guid household, string title)
    {
        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title,
                ingredientGroups = new object[]
                {
                    new
                    {
                        name = "Soup",
                        lines = new object[]
                        {
                            new
                            {
                                text = "1/3 cup red lentils",
                                quantity = new { numerator = 1, denominator = 3 },
                                unit = "cup",
                                food = "red lentils",
                            },
                        },
                    },
                },
                stepGroups = new object[]
                {
                    new { name = "Cook", steps = new[] { new { text = "Simmer." } } },
                },
            }
        );
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> HouseholdOf(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task Register(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
                displayName,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
