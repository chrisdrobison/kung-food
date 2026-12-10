using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

public class CookLogOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_cook_is_recorded_shown_on_the_recipe_changed_and_deleted()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var recipe = await MakeRecipe(browser, household);
        var eaters = await (
            await browser.Get($"/api/households/{household}/eaters")
        ).Content.ReadFromJsonAsync<List<JsonElement>>();
        var sam = eaters!.Single().GetProperty("id").GetGuid();
        var url = $"/api/households/{household}/recipes/{recipe}/cook-log";
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

        var recorded = await browser.Post(
            url,
            new
            {
                cookedOn = today,
                scale = new { numerator = 2, denominator = 1 },
                note = "Doubled",
                verdicts = new[]
                {
                    new
                    {
                        eaterId = sam,
                        verdict = "Loved",
                        note = "Seconds",
                    },
                },
            }
        );
        var entry = await recorded.Content.ReadFromJsonAsync<JsonElement>();
        var detail = await ReadRecipe(browser, household, recipe);
        var listed = await ReadList(browser, household);

        await Assert.That(recorded.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(entry.GetProperty("scale").GetProperty("numerator").GetInt32())
            .IsEqualTo(2);
        var summary = detail.GetProperty("cookLog");
        await Assert.That(summary.GetProperty("lastCookedOn").GetString()).IsEqualTo(today);
        await Assert.That(summary.GetProperty("timesCooked").GetInt64()).IsEqualTo(1L);
        await Assert
            .That(summary.GetProperty("verdicts")[0].GetProperty("verdict").GetString())
            .IsEqualTo("Loved");
        await Assert.That(listed.Single().GetProperty("lastCookedOn").GetString()).IsEqualTo(today);

        var entryId = entry.GetProperty("id").GetGuid();
        var changed = await browser.Put(
            $"{url}/{entryId}",
            new
            {
                cookedOn = today,
                scale = new { numerator = 1, denominator = 1 },
                verdicts = new[] { new { eaterId = sam, verdict = "Tolerated" } },
            }
        );
        var after = await ReadRecipe(browser, household, recipe);

        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                after
                    .GetProperty("cookLog")
                    .GetProperty("verdicts")[0]
                    .GetProperty("verdict")
                    .GetString()
            )
            .IsEqualTo("Tolerated");

        var deleted = await browser.Delete($"{url}/{entryId}");
        var empty = await ReadRecipe(browser, household, recipe);

        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(empty.TryGetProperty("cookLog", out _)).IsFalse();
        var log = await (await browser.Get(url)).Content.ReadFromJsonAsync<List<JsonElement>>();
        await Assert.That(log!).IsEmpty();
    }

    [Test]
    public async Task A_date_in_the_future_and_another_household_are_refused()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var household = await HouseholdOf(samsBrowser);
        var recipe = await MakeRecipe(samsBrowser, household);
        var url = $"/api/households/{household}/recipes/{recipe}/cook-log";
        var future = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10).ToString("yyyy-MM-dd");

        var tooLate = await samsBrowser.Post(
            url,
            new { cookedOn = future, verdicts = Array.Empty<object>() }
        );
        var asAlex = await alexsBrowser.Get(url);

        await Assert.That(tooLate.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                (await tooLate.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:cook-log-date-invalid");
        await Assert.That(asAlex.StatusCode).IsNotEqualTo(HttpStatusCode.OK);
    }

    private static async Task<Guid> MakeRecipe(Browser browser, Guid household)
    {
        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Pancakes",
                ingredientGroups = new object[]
                {
                    new { name = (string?)null, lines = new object[] { new { text = "2 eggs" } } },
                },
                stepGroups = new object[]
                {
                    new { name = (string?)null, steps = new[] { new { text = "Whisk." } } },
                },
            }
        );
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> ReadRecipe(
        Browser browser,
        Guid household,
        Guid recipe
    ) =>
        await (
            await browser.Get($"/api/households/{household}/recipes/{recipe}")
        ).Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<List<JsonElement>> ReadList(Browser browser, Guid household) =>
        (
            await (
                await browser.Get($"/api/households/{household}/recipes")
            ).Content.ReadFromJsonAsync<List<JsonElement>>()
        )!;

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
