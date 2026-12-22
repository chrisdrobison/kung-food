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
    public async Task A_photo_added_over_the_api_becomes_ready_and_a_variant_is_served_over_http()
    {
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);
        var recipeId = await CreateRecipe(browser, household);
        var photoPath = $"/api/households/{household}/recipes/{recipeId}/photo";

        var accepted = await browser.Put(
            photoPath,
            CreateUploadForm("portrait-1536.jpg", "image/jpeg")
        );
        var photo = await WaitUntilSettled(browser, household, recipeId);

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(photo.GetProperty("state").GetString()).IsEqualTo("Ready");

        var version = photo.GetProperty("version").GetString();
        var served = await browser.Get($"{photoPath}/640.avif?v={version}");
        var bytes = await served.Content.ReadAsByteArrayAsync();
        await Assert.That(served.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(served.Content.Headers.ContentType?.MediaType).IsEqualTo("image/avif");
        await Assert.That(bytes.Length).IsGreaterThan(0);
    }

    private static MultipartFormDataContent CreateUploadForm(string fixture, string contentType) =>
        CreateUploadForm(ImageFixtures.Read(fixture), fixture, contentType);

    private static MultipartFormDataContent CreateUploadForm(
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
