using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

public class AnsweringAPlannedMealOverTheApi
{
    private const string Monday = "2026-12-14";
    private const string Tuesday = "2026-12-15";
    private const string Wednesday = "2026-12-16";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_cook_recorded_against_a_planned_meal_shows_cooked_with_verdicts_a_second_is_refused_and_deleting_it_asks_again()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var dal = await MakeRecipe(browser, household, "Dal");
        var sam = await SamOf(browser, household);
        var plan = $"/api/households/{household}/week-plans/{Monday}";
        var log = $"/api/households/{household}/recipes/{dal}/cook-log";
        var mealId = await PlanDal(browser, plan, dal);
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

        var recorded = await browser.Post(
            log,
            new
            {
                cookedOn = today,
                scale = new { numerator = 2, denominator = 1 },
                verdicts = new[] { new { eaterId = sam, verdict = "Loved" } },
                plannedMeal = new { week = Monday, mealId },
            }
        );
        var entry = await recorded.Content.ReadFromJsonAsync<JsonElement>();
        var cooked = (await ReadMeal(browser, plan)).GetProperty("outcome");

        await Assert.That(recorded.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(cooked.GetProperty("kind").GetString()).IsEqualTo("Cooked");
        await Assert
            .That(cooked.GetProperty("entryId").GetGuid())
            .IsEqualTo(entry.GetProperty("id").GetGuid());
        await Assert.That(cooked.GetProperty("cookedOn").GetString()).IsEqualTo(today);
        var verdicts = cooked.GetProperty("verdicts");
        await Assert.That(verdicts.GetArrayLength()).IsEqualTo(1);
        await Assert.That(verdicts[0].GetProperty("eaterId").GetGuid()).IsEqualTo(sam);
        await Assert.That(verdicts[0].GetProperty("verdict").GetString()).IsEqualTo("Loved");

        var second = await browser.Post(
            log,
            new
            {
                cookedOn = today,
                verdicts = Array.Empty<object>(),
                plannedMeal = new { week = Monday, mealId },
            }
        );
        var entries = await (await browser.Get(log)).Content.ReadFromJsonAsync<List<JsonElement>>();

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert
            .That(
                (await second.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:planned-meal-already-recorded");
        await Assert.That(entries!.Count).IsEqualTo(1);

        var deleted = await browser.Delete($"{log}/{entry.GetProperty("id").GetGuid()}");
        var asked = (await ReadMeal(browser, plan)).GetProperty("outcome");

        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(asked.GetProperty("kind").GetString()).IsEqualTo("None");
        await Assert.That(asked.TryGetProperty("entryId", out _)).IsFalse();
    }

    [Test]
    public async Task Skipping_a_meal_is_kept_and_undoing_it_asks_again()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var dal = await MakeRecipe(browser, household, "Dal");
        var plan = $"/api/households/{household}/week-plans/{Monday}";
        var mealId = await PlanDal(browser, plan, dal);

        var skipped = await browser.Put(
            $"{plan}/meals/{mealId}/skipped",
            new { skipped = true, today = Wednesday }
        );
        var kept = (await ReadMeal(browser, plan)).GetProperty("outcome");
        var early = await browser.Put(
            $"{plan}/meals/{mealId}/skipped",
            new { skipped = true, today = Monday }
        );
        var undone = await browser.Put(
            $"{plan}/meals/{mealId}/skipped",
            new { skipped = false, today = Wednesday }
        );
        var asked = (await ReadMeal(browser, plan)).GetProperty("outcome");

        await Assert.That(skipped.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(kept.GetProperty("kind").GetString()).IsEqualTo("Skipped");
        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(undone.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(asked.GetProperty("kind").GetString()).IsEqualTo("None");
    }

    private static async Task<Guid> PlanDal(Browser browser, string plan, Guid dal)
    {
        var added = await browser.Post(
            $"{plan}/meals",
            new
            {
                day = Tuesday,
                kind = "Recipe",
                recipeId = dal,
            }
        );
        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await added.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("meals")[0]
            .GetProperty("id")
            .GetGuid();
    }

    private static async Task<JsonElement> ReadMeal(Browser browser, string plan) =>
        (await (await browser.Get(plan)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
            "meals"
        )[0];

    private static async Task<Guid> SamOf(Browser browser, Guid household)
    {
        var eaters = await (
            await browser.Get($"/api/households/{household}/eaters")
        ).Content.ReadFromJsonAsync<List<JsonElement>>();
        return eaters!.Single().GetProperty("id").GetGuid();
    }

    private static async Task<Guid> MakeRecipe(Browser browser, Guid household, string title)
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
                        name = (string?)null,
                        lines = new object[]
                        {
                            new
                            {
                                text = "200 g flour",
                                quantity = new { numerator = 200, denominator = 1 },
                                unit = "g",
                                food = "flour",
                            },
                        },
                    },
                },
                stepGroups = new object[]
                {
                    new { name = (string?)null, steps = new[] { new { text = "Mix." } } },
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
