using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Recipes;

public class ArchiveRestoresOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_archive_brought_into_another_household_makes_its_cookbook_and_again_makes_none()
    {
        using var maker = CreateBrowser();
        using var receiver = CreateBrowser();
        await Register(maker, "Sam");
        await Register(receiver, "Lee");
        var from = await GetHouseholdIdAsync(maker);
        var to = await GetHouseholdIdAsync(receiver);
        await CreateCookbookWithRecipesAsync(
            maker,
            from,
            "Soups",
            await CreateRecipe(maker, from, "Lentil soup")
        );
        var archive = await (
            await maker.Get($"/api/households/{from}/export")
        ).Content.ReadAsByteArrayAsync();

        var first = await BringIn(receiver, to, archive);
        var second = await BringIn(receiver, to, archive);

        await Assert
            .That(first.GetProperty("summary").GetProperty("cookbooksMade")[0].GetString())
            .IsEqualTo("Soups");
        var cookbooks = await GetCookbooksAsync(receiver, to);
        await Assert.That(cookbooks.Count).IsEqualTo(1);
        await Assert.That(cookbooks[0].GetProperty("name").GetString()).IsEqualTo("Soups");
        await Assert.That(cookbooks[0].GetProperty("recipeCount").GetInt32()).IsEqualTo(1);
        foreach (var changed in new[] { "cookbooksMade", "cookbooksFilled" })
            await Assert
                .That(second.GetProperty("summary").GetProperty(changed).GetArrayLength())
                .IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_already_here_still_joins_the_cookbook_the_archive_puts_it_in()
    {
        using var maker = CreateBrowser();
        using var receiver = CreateBrowser();
        await Register(maker, "Sam");
        await Register(receiver, "Lee");
        var from = await GetHouseholdIdAsync(maker);
        var to = await GetHouseholdIdAsync(receiver);
        await CreateCookbookWithRecipesAsync(
            maker,
            from,
            "Soups",
            await CreateRecipe(maker, from, "Lentil soup")
        );
        var archive = await (
            await maker.Get($"/api/households/{from}/export")
        ).Content.ReadAsByteArrayAsync();
        await BringIn(receiver, to, archive);
        var soups = (await GetCookbooksAsync(receiver, to))[0].GetProperty("id").GetGuid();
        var brought = (await ListTitlesAsync(receiver, to, soups)).Single();
        await receiver.Delete($"/api/households/{to}/cookbooks/{soups}/recipes/{brought.Id}");

        var second = await BringIn(receiver, to, archive);

        var summary = second.GetProperty("summary");
        await Assert.That(summary.GetProperty("alreadyHere").GetInt32()).IsEqualTo(1);
        await Assert.That(summary.GetProperty("cookbooksMade").GetArrayLength()).IsEqualTo(0);
        await Assert.That(summary.GetProperty("cookbooksFilled")[0].GetString()).IsEqualTo("Soups");
        await Assert
            .That((await ListTitlesAsync(receiver, to, soups)).Select(r => r.Id))
            .IsEquivalentTo([brought.Id]);
    }

    [Test]
    public async Task A_cookbook_that_exists_under_the_same_name_gets_only_the_recipes_it_lacks_at_its_end_and_keeps_its_own_name()
    {
        using var maker = CreateBrowser();
        using var receiver = CreateBrowser();
        await Register(maker, "Sam");
        await Register(receiver, "Lee");
        var from = await GetHouseholdIdAsync(maker);
        var to = await GetHouseholdIdAsync(receiver);
        var toast = await CreateRecipe(maker, from, "Toast");
        var pie = await CreateRecipe(maker, from, "Pie");
        await CreateCookbookWithRecipesAsync(maker, from, "Weeknights", toast, pie);
        await CreateCookbookWithRecipesAsync(maker, from, "Holidays", pie);
        var archive = await (
            await maker.Get($"/api/households/{from}/export")
        ).Content.ReadAsByteArrayAsync();
        var mine = await CreateRecipe(receiver, to, "Lee's chili");
        var book = await CreateCookbookWithRecipesAsync(receiver, to, "WEEKNIGHTS", mine);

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
            .That((await ListTitlesAsync(receiver, to, book)).Select(r => r.Title))
            .IsEquivalentTo(["Lee's chili", "Toast", "Pie"], CollectionOrdering.Matching);
        await Assert
            .That(
                (await GetCookbooksAsync(receiver, to)).Select(c =>
                    c.GetProperty("name").GetString()!
                )
            )
            .IsEquivalentTo(["Holidays", "WEEKNIGHTS"], CollectionOrdering.Matching);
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

    private static async Task<List<JsonElement>> GetCookbooksAsync(
        Browser browser,
        Guid household
    ) =>
        [
            .. (
                await (
                    await browser.Get($"/api/households/{household}/cookbooks")
                ).Content.ReadFromJsonAsync<JsonElement>()
            ).EnumerateArray(),
        ];

    private static async Task<List<(Guid Id, string Title)>> ListTitlesAsync(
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

    private static async Task<JsonElement> BringIn(Browser browser, Guid household, byte[] archive)
    {
        var started = await browser.Post(
            $"/api/households/{household}/archive-restores",
            CreateUploadForm(archive, "kung-food.zip", "application/zip")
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
