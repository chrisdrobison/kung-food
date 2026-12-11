using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

public class ShoppingListOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Two_recipes_merge_into_one_estimated_item_and_the_list_is_kept_checked_and_cleared()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var bread = await MakeRecipe(browser, household, "Bread", "200 g flour", 200, "g", "flour");
        var cake = await MakeRecipe(
            browser,
            household,
            "Cake",
            "1 cup all-purpose flour",
            1,
            "cup",
            "all-purpose flour"
        );
        var url = $"/api/households/{household}/shopping-list";

        var first = await browser.Put($"{url}/recipes/{bread}", new { });
        var both = await browser.Put($"{url}/recipes/{cake}", new { });

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(both.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var flour = Items(await both.Content.ReadFromJsonAsync<JsonElement>()).Single();
        await Assert.That(flour.GetProperty("foodId").GetString()).IsEqualTo("flour");
        var amount = flour.GetProperty("amount");
        await Assert.That(amount.GetProperty("estimate").GetBoolean()).IsTrue();
        var part = amount.GetProperty("parts").EnumerateArray().Single();
        await Assert.That(part.GetProperty("unit").GetString()).IsEqualTo("g");
        await Assert
            .That(part.GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(325L);
        await Assert.That(RecipeTitles(flour)).IsEquivalentTo(new[] { "Bread", "Cake" });

        var removed = await browser.Delete($"{url}/recipes/{bread}");
        var left = Items(await removed.Content.ReadFromJsonAsync<JsonElement>()).Single();

        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(RecipeTitles(left)).IsEquivalentTo(new[] { "Cake" });
        await Assert
            .That(left.GetProperty("amount").GetProperty("estimate").GetBoolean())
            .IsFalse();
        var cup = left.GetProperty("amount").GetProperty("parts").EnumerateArray().Single();
        await Assert.That(cup.GetProperty("unit").GetString()).IsEqualTo("cup");
        await Assert
            .That(cup.GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(1L);
        await Assert
            .That(cup.GetProperty("quantity").GetProperty("denominator").GetInt64())
            .IsEqualTo(1L);

        var added = await browser.Post($"{url}/items", new { text = "oat milk" });
        var afterAdd = await added.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var beverages = afterAdd
            .GetProperty("aisles")
            .EnumerateArray()
            .Single(a =>
                a.TryGetProperty("aisle", out var name) && name.GetString() == "Beverages"
            );
        var oatMilk = beverages.GetProperty("items").EnumerateArray().Single();
        await Assert.That(oatMilk.GetProperty("foodId").GetString()).IsEqualTo("oat-milk");

        var oatMilkId = oatMilk.GetProperty("id").GetGuid();
        var checkedOff = await browser.Put(
            $"{url}/items/{oatMilkId}/checked",
            new { @checked = true }
        );
        var reread = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(checkedOff.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                Items(reread)
                    .Single(i => i.GetProperty("id").GetGuid() == oatMilkId)
                    .GetProperty("checked")
                    .GetBoolean()
            )
            .IsTrue();

        var cleared = await browser.Delete($"{url}/checked");
        var afterClear = Items(await cleared.Content.ReadFromJsonAsync<JsonElement>());

        await Assert.That(cleared.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(afterClear.Count).IsEqualTo(1);
        await Assert.That(afterClear.Single().GetProperty("foodId").GetString()).IsEqualTo("flour");

        var flourId = afterClear.Single().GetProperty("id").GetGuid();
        var deleted = await browser.Delete($"{url}/items/{flourId}");
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(Items(await deleted.Content.ReadFromJsonAsync<JsonElement>())).IsEmpty();
    }

    [Test]
    public async Task An_item_sent_twice_with_the_same_id_is_kept_once_and_a_line_that_joined_is_recognised()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var pie = await MakeRecipe(browser, household, "Pie", "200 g flour", 200, "g", "flour");
        var url = $"/api/households/{household}/shopping-list";
        await browser.Put($"{url}/recipes/{pie}", new { });
        var oatMilk = Guid.NewGuid();
        var lemons = Guid.NewGuid();

        var first = await browser.Post($"{url}/items", new { text = "oat milk", id = oatMilk });
        var again = await browser.Post($"{url}/items", new { text = "oat milk", id = oatMilk });
        var joined = await browser.Post($"{url}/items", new { text = "300 g flour", id = lemons });
        var joinedAgain = await browser.Post(
            $"{url}/items",
            new { text = "300 g flour", id = lemons }
        );
        var bad = await browser.Post($"{url}/items", new { text = "flour", id = "nope" });

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var afterFirst = await first.Content.ReadFromJsonAsync<JsonElement>();
        var afterAgain = await again.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(afterAgain.GetProperty("version").GetInt64())
            .IsEqualTo(afterFirst.GetProperty("version").GetInt64());
        var final = await joinedAgain.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(joined.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(Items(final).Count).IsEqualTo(2);
        await Assert
            .That(Items(final).Count(i => i.GetProperty("id").GetGuid() == oatMilk))
            .IsEqualTo(1);
        var flourItem = Items(final).Single(i => i.GetProperty("foodId").GetString() == "flour");
        await Assert.That(flourItem.GetProperty("contributions").GetArrayLength()).IsEqualTo(2);
        await Assert.That(bad.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Another_household_gets_404_on_every_endpoint_and_sees_an_empty_list_of_its_own()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var sams = await HouseholdOf(samsBrowser);
        var alexs = await HouseholdOf(alexsBrowser);
        var recipe = await MakeRecipe(samsBrowser, sams, "Bread", "200 g flour", 200, "g", "flour");
        var url = $"/api/households/{sams}/shopping-list";
        var put = await samsBrowser.Put($"{url}/recipes/{recipe}", new { });
        var item = Items(await put.Content.ReadFromJsonAsync<JsonElement>())
            .Single()
            .GetProperty("id")
            .GetGuid();

        var responses = new[]
        {
            await alexsBrowser.Get(url),
            await alexsBrowser.Put($"{url}/recipes/{recipe}", new { }),
            await alexsBrowser.Delete($"{url}/recipes/{recipe}"),
            await alexsBrowser.Post($"{url}/items", new { text = "oat milk" }),
            await alexsBrowser.Put($"{url}/items/{item}/checked", new { @checked = true }),
            await alexsBrowser.Delete($"{url}/items/{item}"),
            await alexsBrowser.Delete($"{url}/checked"),
        };
        var own = await alexsBrowser.Get($"/api/households/{alexs}/shopping-list");
        var asAlexOnHerOwn = await alexsBrowser.Put(
            $"/api/households/{alexs}/shopping-list/recipes/{recipe}",
            new { }
        );
        var stillThere = Items(
            await (await samsBrowser.Get(url)).Content.ReadFromJsonAsync<JsonElement>()
        );

        await Assert
            .That(responses.Select(r => r.StatusCode))
            .IsEquivalentTo(Enumerable.Repeat(HttpStatusCode.NotFound, 7));
        await Assert.That(own.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(Items(await own.Content.ReadFromJsonAsync<JsonElement>())).IsEmpty();
        await Assert.That(asAlexOnHerOwn.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(stillThere.Count).IsEqualTo(1);
        await Assert.That(stillThere.Single().GetProperty("checked").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task A_read_during_changes_never_carries_a_version_newer_than_its_items()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var url = $"/api/households/{household}/shopping-list";
        const int changes = 40;

        var writing = Task.Run(async () =>
        {
            for (var n = 1; n <= changes; n++)
                await browser.Post($"{url}/items", new { text = $"zzthing{n}" });
        });
        var torn = new List<string>();
        while (!writing.IsCompleted)
        {
            var read = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
            var version = read.GetProperty("version").GetInt64();
            if (Items(read).Count < version)
                torn.Add($"version {version} with {Items(read).Count} items");
        }
        await writing;
        var last = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(torn).IsEmpty();
        await Assert.That(Items(last).Count).IsEqualTo(changes);
        await Assert.That(last.GetProperty("version").GetInt64()).IsEqualTo(changes);
    }

    private static List<JsonElement> Items(JsonElement list) =>
        [
            .. list.GetProperty("aisles")
                .EnumerateArray()
                .SelectMany(a => a.GetProperty("items").EnumerateArray()),
        ];

    private static IEnumerable<string> RecipeTitles(JsonElement item) =>
        item.GetProperty("contributions")
            .EnumerateArray()
            .Select(c => c.GetProperty("recipeTitle").GetString()!)
            .Distinct();

    private static async Task<Guid> MakeRecipe(
        Browser browser,
        Guid household,
        string title,
        string line,
        int amount,
        string unit,
        string food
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
                                quantity = new { numerator = amount, denominator = 1 },
                                unit,
                                food,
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
