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

public class ArchiveRestoresOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_archive_downloaded_from_one_household_is_brought_into_another_with_its_photo_and_cookbook_and_again_adds_nothing()
    {
        using var maker = NewBrowser();
        using var receiver = NewBrowser();
        await Register(maker, "Sam");
        await Register(receiver, "Lee");
        var from = await HouseholdOf(maker);
        var to = await HouseholdOf(receiver);
        var recipeId = await CreateRecipe(maker, from, "Lentil soup");
        var photoBytes = ImageFixtures.Read("portrait-1536.jpg");
        await maker.Put(
            $"/api/households/{from}/recipes/{recipeId}/photo",
            Upload(photoBytes, "portrait-1536.jpg", "image/jpeg")
        );
        await WaitUntilPhotoSettled(maker, from, recipeId);
        var cookbook = await maker.Post(
            $"/api/households/{from}/cookbooks",
            new { name = "Soups" }
        );
        var cookbookId = (await cookbook.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        await maker.Put($"/api/households/{from}/cookbooks/{cookbookId}/recipes/{recipeId}", null);
        var archive = await (
            await maker.Get($"/api/households/{from}/export")
        ).Content.ReadAsByteArrayAsync();

        var first = await BringIn(receiver, to, archive);
        var second = await BringIn(receiver, to, archive);

        await Assert.That(first.GetProperty("state").GetString()).IsEqualTo("Done");
        var summary = first.GetProperty("summary");
        await Assert.That(summary.GetProperty("added").GetInt32()).IsEqualTo(1);
        await Assert.That(summary.GetProperty("photosAdded").GetInt32()).IsEqualTo(1);
        await Assert.That(summary.GetProperty("unreadable").GetArrayLength()).IsEqualTo(0);
        await Assert.That(summary.GetProperty("cookbooksMade")[0].GetString()).IsEqualTo("Soups");
        var recipes = await (
            await receiver.Get($"/api/households/{to}/recipes")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(recipes.GetArrayLength()).IsEqualTo(1);
        var newId = recipes[0].GetProperty("id").GetGuid();
        await Assert.That(newId).IsNotEqualTo(recipeId);
        await WaitUntilPhotoSettled(receiver, to, newId);
        var brought = await (
            await receiver.Get($"/api/households/{to}/recipes/{newId}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(brought.GetProperty("title").GetString()).IsEqualTo("Lentil soup");
        await Assert.That(brought.GetProperty("version").GetInt32()).IsEqualTo(1);
        await Assert
            .That(brought.GetProperty("photo").GetProperty("state").GetString())
            .IsEqualTo("Ready");
        var cookbooks = await (
            await receiver.Get($"/api/households/{to}/cookbooks")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(cookbooks.GetArrayLength()).IsEqualTo(1);
        await Assert.That(cookbooks[0].GetProperty("name").GetString()).IsEqualTo("Soups");
        await Assert.That(cookbooks[0].GetProperty("recipeCount").GetInt32()).IsEqualTo(1);
        await Assert
            .That(second.GetProperty("summary").GetProperty("added").GetInt32())
            .IsEqualTo(0);
        await Assert
            .That(second.GetProperty("summary").GetProperty("alreadyHere").GetInt32())
            .IsEqualTo(1);
        var after = await (
            await receiver.Get($"/api/households/{to}/recipes")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(after.GetArrayLength()).IsEqualTo(1);
        foreach (var changed in new[] { "cookbooksMade", "cookbooksFilled" })
            await Assert
                .That(second.GetProperty("summary").GetProperty(changed).GetArrayLength())
                .IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_already_here_still_joins_the_cookbook_the_archive_puts_it_in()
    {
        using var maker = NewBrowser();
        using var receiver = NewBrowser();
        await Register(maker, "Sam");
        await Register(receiver, "Lee");
        var from = await HouseholdOf(maker);
        var to = await HouseholdOf(receiver);
        await Collect(maker, from, "Soups", await CreateRecipe(maker, from, "Lentil soup"));
        var archive = await (
            await maker.Get($"/api/households/{from}/export")
        ).Content.ReadAsByteArrayAsync();
        await BringIn(receiver, to, archive);
        var soups = (await Cookbooks(receiver, to))[0].GetProperty("id").GetGuid();
        var brought = (await Titles(receiver, to, soups)).Single();
        await receiver.Delete($"/api/households/{to}/cookbooks/{soups}/recipes/{brought.Id}");

        var second = await BringIn(receiver, to, archive);

        var summary = second.GetProperty("summary");
        await Assert.That(summary.GetProperty("alreadyHere").GetInt32()).IsEqualTo(1);
        await Assert.That(summary.GetProperty("cookbooksMade").GetArrayLength()).IsEqualTo(0);
        await Assert.That(summary.GetProperty("cookbooksFilled")[0].GetString()).IsEqualTo("Soups");
        await Assert
            .That((await Titles(receiver, to, soups)).Select(r => r.Id))
            .IsEquivalentTo([brought.Id]);
    }

    [Test]
    public async Task A_cookbook_that_exists_under_the_same_name_gets_only_the_recipes_it_lacks_at_its_end_and_keeps_its_own_name()
    {
        using var maker = NewBrowser();
        using var receiver = NewBrowser();
        await Register(maker, "Sam");
        await Register(receiver, "Lee");
        var from = await HouseholdOf(maker);
        var to = await HouseholdOf(receiver);
        var toast = await CreateRecipe(maker, from, "Toast");
        var pie = await CreateRecipe(maker, from, "Pie");
        await Collect(maker, from, "Weeknights", toast, pie);
        await Collect(maker, from, "Holidays", pie);
        var archive = await (
            await maker.Get($"/api/households/{from}/export")
        ).Content.ReadAsByteArrayAsync();
        var mine = await CreateRecipe(receiver, to, "Lee's chili");
        var book = await Collect(receiver, to, "WEEKNIGHTS", mine);

        var restore = await BringIn(receiver, to, archive);

        var summary = restore.GetProperty("summary");
        await Assert
            .That(summary.GetProperty("cookbooksMade").EnumerateArray().Select(n => n.GetString()!))
            .IsEquivalentTo(["Holidays"]);
        await Assert
            .That(
                summary.GetProperty("cookbooksFilled").EnumerateArray().Select(n => n.GetString()!)
            )
            .IsEquivalentTo(["WEEKNIGHTS"]);
        await Assert
            .That((await Titles(receiver, to, book)).Select(r => r.Title))
            .IsEquivalentTo(["Lee's chili", "Toast", "Pie"], CollectionOrdering.Matching);
        await Assert
            .That((await Cookbooks(receiver, to)).Select(c => c.GetProperty("name").GetString()!))
            .IsEquivalentTo(["Holidays", "WEEKNIGHTS"], CollectionOrdering.Matching);
    }

    private static async Task<Guid> Collect(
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

    private static async Task<List<JsonElement>> Cookbooks(Browser browser, Guid household) =>
        [
            .. (
                await (
                    await browser.Get($"/api/households/{household}/cookbooks")
                ).Content.ReadFromJsonAsync<JsonElement>()
            ).EnumerateArray(),
        ];

    private static async Task<List<(Guid Id, string Title)>> Titles(
        Browser browser,
        Guid household,
        Guid cookbook
    ) =>
        [
            .. (
                await (
                    await browser.Get($"/api/households/{household}/cookbooks/{cookbook}")
                ).Content.ReadFromJsonAsync<JsonElement>()
            )
                .GetProperty("recipes")
                .EnumerateArray()
                .Select(r => (r.GetProperty("id").GetGuid(), r.GetProperty("title").GetString()!)),
        ];

    [Test]
    public async Task A_refused_archive_is_a_problem_and_another_household_and_a_signed_out_request_cannot_read_a_restore()
    {
        using var owner = NewBrowser();
        using var other = NewBrowser();
        using var signedOut = NewBrowser();
        await Register(owner, "Ola");
        await Register(other, "Ben");
        var household = await HouseholdOf(owner);
        var notAZip = await owner.Post(
            $"/api/households/{household}/archive-restores",
            Upload("plain text"u8.ToArray(), "notes.zip", "application/zip")
        );
        var started = await owner.Post(
            $"/api/households/{household}/archive-restores",
            Upload(EmptyArchive(), "kung-food.zip", "application/zip")
        );
        var id = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var path = $"/api/households/{household}/archive-restores/{id}";

        var mine = await owner.Get(path);
        var theirs = await other.Get(path);
        var theirList = await other.Get($"/api/households/{household}/archive-restores");
        var anonymous = await signedOut.Get(path);

        await Assert.That(notAZip.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(mine.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(theirs.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(theirList.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(anonymous.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static byte[] EmptyArchive()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
            writer.Write("""{"formatVersion":1,"counts":{}}""");
        }
        return buffer.ToArray();
    }

    private static MultipartFormDataContent Upload(
        byte[] bytes,
        string fileName,
        string contentType
    )
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task<JsonElement> BringIn(Browser browser, Guid household, byte[] archive)
    {
        var started = await browser.Post(
            $"/api/households/{household}/archive-restores",
            Upload(archive, "kung-food.zip", "application/zip")
        );
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        var id = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var until = DateTimeOffset.UtcNow.AddSeconds(120);
        while (true)
        {
            var read = await (
                await browser.Get($"/api/households/{household}/archive-restores/{id}")
            ).Content.ReadFromJsonAsync<JsonElement>();
            if (read.GetProperty("state").GetString() is "Done" or "Failed")
                return read;
            if (DateTimeOffset.UtcNow > until)
                throw new TimeoutException(
                    "The archive was still being brought in after 120 seconds."
                );
            await Task.Delay(500);
        }
    }

    private static async Task WaitUntilPhotoSettled(Browser browser, Guid household, Guid recipeId)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(180);
        while (true)
        {
            var recipe = await (
                await browser.Get($"/api/households/{household}/recipes/{recipeId}")
            ).Content.ReadFromJsonAsync<JsonElement>();
            if (
                recipe.TryGetProperty("photo", out var photo)
                && photo.ValueKind == JsonValueKind.Object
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
