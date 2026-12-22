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
        using var browser = System.CreateBrowser();
        await RegisterWithPasskeyAsync(browser, "Sam");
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
}
