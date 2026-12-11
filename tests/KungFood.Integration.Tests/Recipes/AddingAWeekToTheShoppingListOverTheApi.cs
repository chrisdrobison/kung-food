using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

public class AddingAWeekToTheShoppingListOverTheApi
{
    private const string Monday = "2026-12-14";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_week_of_two_recipes_sharing_a_food_lands_as_merged_items_in_one_version_step_and_the_week_remembers_when()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var bread = await MakeRecipe(browser, household, "Bread", "2 cups flour", 2);
        var cake = await MakeRecipe(browser, household, "Cake", "1 cup flour", 1);
        var week = $"/api/households/{household}/week-plans/{Monday}";
        await browser.Post(
            $"{week}/meals",
            new
            {
                day = "2026-12-15",
                kind = "Recipe",
                recipeId = bread,
            }
        );
        await browser.Post(
            $"{week}/meals",
            new
            {
                day = "2026-12-18",
                kind = "Recipe",
                recipeId = bread,
                scale = new { numerator = 2, denominator = 1 },
            }
        );
        await browser.Post(
            $"{week}/meals",
            new
            {
                day = "2026-12-17",
                kind = "Recipe",
                recipeId = cake,
            }
        );
        await browser.Post($"{week}/meals", new { day = "2026-12-19", kind = "EatingOut" });
        var planned = await (await browser.Get(week)).Content.ReadFromJsonAsync<JsonElement>();
        var mealIds = planned
            .GetProperty("meals")
            .EnumerateArray()
            .Select(m => m.GetProperty("id").GetGuid())
            .ToArray();
        var listUrl = $"/api/households/{household}/shopping-list";
        var before = (await (await browser.Get(listUrl)).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("version")
            .GetInt64();

        var added = await browser.Post($"{week}/shopping-list", new { mealIds });

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var answer = await added.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(answer.GetProperty("recipesAdded").GetInt32()).IsEqualTo(2);
        await Assert.That(answer.GetProperty("replacedRecipeIds").GetArrayLength()).IsEqualTo(0);
        await Assert
            .That(answer.GetProperty("shoppingListVersion").GetInt64())
            .IsEqualTo(before + 1);
        var list = await (await browser.Get(listUrl)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(list.GetProperty("version").GetInt64()).IsEqualTo(before + 1);
        var flour = list.GetProperty("aisles")
            .EnumerateArray()
            .SelectMany(a => a.GetProperty("items").EnumerateArray())
            .Single();
        await Assert
            .That(
                flour
                    .GetProperty("contributions")
                    .EnumerateArray()
                    .Select(c => c.GetProperty("recipeTitle").GetString()!)
            )
            .IsEquivalentTo(new[] { "Bread", "Cake" });
        var cups = flour.GetProperty("amount").GetProperty("parts").EnumerateArray().Single();
        await Assert.That(cups.GetProperty("unit").GetString()).IsEqualTo("cup");
        await Assert
            .That(cups.GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(7L);

        var reloaded = await (await browser.Get(week)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(reloaded.GetProperty("addedToShoppingAt").ValueKind)
            .IsEqualTo(JsonValueKind.String);
        await Assert
            .That(
                (
                    await (
                        await browser.Get($"/api/households/{household}/week-plans/2026-12-21")
                    ).Content.ReadFromJsonAsync<JsonElement>()
                )
                    .GetProperty("addedToShoppingAt")
                    .ValueKind
            )
            .IsEqualTo(JsonValueKind.Null);
    }

    private static async Task<Guid> MakeRecipe(
        Browser browser,
        Guid household,
        string title,
        string line,
        int cups
    )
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
                                text = line,
                                quantity = new { numerator = cups, denominator = 1 },
                                unit = "cup",
                                food = "flour",
                            },
                        },
                    },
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
