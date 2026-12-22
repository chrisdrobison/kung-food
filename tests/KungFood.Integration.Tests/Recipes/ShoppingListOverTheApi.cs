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
    public async Task A_read_during_changes_never_carries_a_version_newer_than_its_items()
    {
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);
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
            if (GetItems(read).Count < version)
                torn.Add($"version {version} with {GetItems(read).Count} items");
        }
        await writing;
        var last = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(torn).IsEmpty();
        await Assert.That(GetItems(last).Count).IsEqualTo(changes);
        await Assert.That(last.GetProperty("version").GetInt64()).IsEqualTo(changes);
    }

    private static List<JsonElement> GetItems(JsonElement list) =>
        [
            .. list.GetProperty("aisles")
                .EnumerateArray()
                .SelectMany(a => a.GetProperty("items").EnumerateArray()),
        ];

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
