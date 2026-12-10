using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Recipes;

public class RecipePhotosOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_photo_is_added_made_into_sizes_in_the_background_served_privately_and_removed()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var recipeId = await CreateRecipe(browser, household);
        var photoPath = $"/api/households/{household}/recipes/{recipeId}/photo";

        var accepted = await browser.Put(photoPath, Upload("portrait-1536.jpg", "image/jpeg"));
        var photo = await WaitUntilSettled(browser, household, recipeId);

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(photo.GetProperty("state").GetString()).IsEqualTo("Ready");
        await Assert.That(photo.GetProperty("width").GetInt32()).IsEqualTo(1536);
        await Assert.That(photo.GetProperty("height").GetInt32()).IsEqualTo(2040);
        await Assert.That(photo.GetProperty("placeholder").GetString()).IsNotEmpty();
        var edges = photo
            .GetProperty("variants")
            .EnumerateArray()
            .Select(v => v.GetProperty("edge").GetInt32());
        await Assert.That(edges).IsEquivalentTo([320, 640, 1280, 1920]);

        var version = photo.GetProperty("version").GetString();
        var served = await browser.Get($"{photoPath}/640.avif?v={version}");
        var bytes = await served.Content.ReadAsByteArrayAsync();
        await Assert.That(served.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(served.Content.Headers.ContentType?.MediaType).IsEqualTo("image/avif");
        await Assert.That(bytes.Length).IsGreaterThan(0);
        var cache = served.Headers.CacheControl!;
        await Assert.That(cache.Private).IsTrue();
        await Assert.That(cache.MaxAge).IsEqualTo(TimeSpan.FromDays(365));
        await Assert.That(cache.Extensions.Any(e => e.Name == "immutable")).IsTrue();
        await Assert
            .That(served.Headers.GetValues("X-Content-Type-Options").Single())
            .IsEqualTo("nosniff");
        await Assert
            .That((await browser.Get($"{photoPath}/original")).StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That((await browser.Get($"{photoPath}/100.webp")).StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);

        var removed = await browser.Delete(photoPath);
        var after = await browser.Get($"{photoPath}/640.avif");
        var recipe = await (
            await browser.Get($"/api/households/{household}/recipes/{recipeId}")
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(recipe.TryGetProperty("photo", out _)).IsFalse();
    }

    [Test]
    public async Task A_second_photo_replaces_the_first_and_a_file_that_is_not_a_photo_is_refused()
    {
        using var browser = NewBrowser();
        await Register(browser, "Pat");
        var household = await HouseholdOf(browser);
        var recipeId = await CreateRecipe(browser, household);
        var photoPath = $"/api/households/{household}/recipes/{recipeId}/photo";
        await browser.Put(photoPath, Upload("portrait-1536.jpg", "image/jpeg"));
        var first = (await WaitUntilSettled(browser, household, recipeId))
            .GetProperty("version")
            .GetString();

        var notAPhoto = await browser.Put(
            photoPath,
            Upload(new byte[] { 0x25, 0x50, 0x44, 0x46 }, "notes.jpg", "image/jpeg")
        );
        var replaced = await browser.Put(photoPath, Upload("orientation-1.jpg", "image/jpeg"));
        var photo = await WaitUntilSettled(browser, household, recipeId);

        await Assert.That(notAPhoto.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(replaced.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(photo.GetProperty("state").GetString()).IsEqualTo("Ready");
        await Assert.That(photo.GetProperty("version").GetString()).IsNotEqualTo(first);
        await Assert.That(photo.GetProperty("width").GetInt32()).IsEqualTo(960);
        var staleVersionStillServes = await browser.Get($"{photoPath}/320.avif?v={first}");
        await Assert.That(staleVersionStillServes.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Another_household_cannot_add_read_or_remove_the_photo_and_a_signed_out_request_is_refused()
    {
        using var owner = NewBrowser();
        using var other = NewBrowser();
        using var signedOut = NewBrowser();
        await Register(owner, "Ola");
        await Register(other, "Ben");
        var household = await HouseholdOf(owner);
        var recipeId = await CreateRecipe(owner, household);
        var photoPath = $"/api/households/{household}/recipes/{recipeId}/photo";
        await owner.Put(photoPath, Upload("orientation-1.jpg", "image/jpeg"));
        await WaitUntilSettled(owner, household, recipeId);

        var added = await other.Put(photoPath, Upload("orientation-1.jpg", "image/jpeg"));
        var read = await other.Get($"{photoPath}/320.avif");
        var removed = await other.Delete(photoPath);
        var anonymous = await signedOut.Get($"{photoPath}/320.avif");

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(anonymous.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That((await owner.Get($"{photoPath}/320.avif")).StatusCode)
            .IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Deleting_the_recipe_takes_its_photo_with_it()
    {
        using var browser = NewBrowser();
        await Register(browser, "Dee");
        var household = await HouseholdOf(browser);
        var recipeId = await CreateRecipe(browser, household);
        var photoPath = $"/api/households/{household}/recipes/{recipeId}/photo";
        await browser.Put(photoPath, Upload("orientation-1.jpg", "image/jpeg"));
        await WaitUntilSettled(browser, household, recipeId);

        var deleted = await browser.Delete($"/api/households/{household}/recipes/{recipeId}");
        var after = await browser.Get($"{photoPath}/320.avif");

        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static MultipartFormDataContent Upload(string fixture, string contentType) =>
        Upload(ImageFixtures.Read(fixture), fixture, contentType);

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

    private static async Task<JsonElement> WaitUntilSettled(
        Browser browser,
        Guid household,
        Guid recipeId
    )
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
                return photo.Clone();
            if (DateTimeOffset.UtcNow > until)
                throw new TimeoutException("The photo was still processing after 180 seconds.");
            await Task.Delay(500);
        }
    }

    private static async Task<Guid> CreateRecipe(Browser browser, Guid household)
    {
        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Lentil soup",
                ingredientGroups = new object[]
                {
                    new { name = "Soup", lines = new object[] { new { text = "red lentils" } } },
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
