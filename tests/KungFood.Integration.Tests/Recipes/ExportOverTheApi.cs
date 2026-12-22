using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Recipes;

public class ExportOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_household_download_counts_its_cookbook_names_the_jpeg_photo_and_carries_the_current_title()
    {
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);
        var recipeId = await CreateRecipe(browser, household, "Lentil soup");
        await Update(browser, household, recipeId, "Lentil soup with lemon");
        await browser.Put(
            $"/api/households/{household}/recipes/{recipeId}/photo",
            CreateUploadForm(ImageFixtures.Read("portrait-1536.jpg"), "portrait-1536.jpg")
        );
        await WaitUntilSettled(browser, household, recipeId);
        await CreateCookbookWithRecipesAsync(browser, household, "Soups", recipeId);

        var response = await browser.Get($"/api/households/{household}/export");

        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        var photo = zip.Entries.Single(e => e.FullName.StartsWith("photos/"));
        await Assert.That(photo.FullName).EndsWith(".jpg");
        using var manifest = JsonDocument.Parse(Read(zip.GetEntry("manifest.json")!));
        await Assert
            .That(manifest.RootElement.GetProperty("counts").GetProperty("cookbooks").GetInt32())
            .IsEqualTo(1);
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
    }

    [Test]
    public async Task A_recipe_in_two_cookbooks_is_listed_in_both_in_each_cookbook_s_order_and_another_household_s_cookbook_is_left_out()
    {
        using var sam = CreateBrowser();
        using var alex = CreateBrowser();
        await Register(sam, "Sam");
        await Register(alex, "Alex");
        var household = await GetHouseholdIdAsync(sam);
        var elsewhere = await GetHouseholdIdAsync(alex);
        var chili = await CreateRecipe(sam, household, "Chili");
        var pie = await CreateRecipe(sam, household, "Pie");
        var weeknights = await CreateCookbookWithRecipesAsync(
            sam,
            household,
            "Weeknights",
            chili,
            pie
        );
        await CreateCookbookWithRecipesAsync(sam, household, "Holidays", pie);
        await sam.Put(
            $"/api/households/{household}/cookbooks/{weeknights}/order",
            new { recipeIds = new[] { pie, chili } }
        );
        await CreateCookbookWithRecipesAsync(
            alex,
            elsewhere,
            "Alex only",
            await CreateRecipe(alex, elsewhere, "Stew")
        );

        var response = await sam.Get($"/api/households/{household}/export");

        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        using var manifest = JsonDocument.Parse(Read(zip.GetEntry("manifest.json")!));
        await Assert
            .That(manifest.RootElement.GetProperty("counts").GetProperty("cookbooks").GetInt32())
            .IsEqualTo(2);
        using var cookbooks = JsonDocument.Parse(Read(zip.GetEntry("cookbooks.json")!));
        var books = cookbooks.RootElement.GetProperty("cookbooks").EnumerateArray().ToList();
        await Assert
            .That(
                books.Select(b =>
                    $"{b.GetProperty("name").GetString()}: {string.Join(", ", b.GetProperty("recipes").EnumerateArray().Select(r => r.GetProperty("title").GetString()))}"
                )
            )
            .IsEquivalentTo(
                ["Holidays: Pie", "Weeknights: Pie, Chili"],
                CollectionOrdering.Matching
            );
        var paths = zip.Entries.Select(e => e.FullName).ToList();
        foreach (var recipe in books[1].GetProperty("recipes").EnumerateArray())
            await Assert.That(paths).Contains(recipe.GetProperty("path").GetString()!);
    }

    private static async Task<Guid> CreateCookbookWithRecipesAsync(
        Browser browser,
        Guid household,
        string name,
        params Guid[] recipes
    )
    {
        var made = await browser.Post($"/api/households/{household}/cookbooks", new { name });
        var id = (await made.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        foreach (var recipe in recipes)
            await browser.Put($"/api/households/{household}/cookbooks/{id}/recipes/{recipe}", null);
        return id;
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static MultipartFormDataContent CreateUploadForm(byte[] bytes, string fileName)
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

    private static async Task<Guid> GetHouseholdIdAsync(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private Browser CreateBrowser() => new(System.App.GetEndpoint("web", "http"));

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
