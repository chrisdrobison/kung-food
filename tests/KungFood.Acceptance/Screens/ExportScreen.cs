using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ExportScreen(Device device)
{
    private string _fileName = "";
    private byte[] _bytes = [];

    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public Task OpenYourAccountAsync() =>
        device
            .Page.GetByRole(AriaRole.Link, new() { NameRegex = new("^(You|Your account)") })
            .ClickAsync();

    public Task DownloadRecipeAsync() =>
        TakeAsync(Main.GetByRole(AriaRole.Link, new() { Name = "Download recipe" }));

    public Task DownloadEverythingAsync() =>
        TakeAsync(Main.GetByRole(AriaRole.Link, new() { Name = "Download everything" }));

    public async Task ShouldBeNamedAsync(string name) =>
        await Assert.That(_fileName).IsEqualTo(name);

    public async Task ShouldBeNamedForTodayAsync() =>
        await Assert.That(_fileName).Matches(@"^kung-food-\d{4}-\d{2}-\d{2}\.zip$");

    public async Task ShouldBeARecipeAsync(string title, string ingredient)
    {
        using var document = JsonDocument.Parse(_bytes);
        var root = document.RootElement;
        await Assert.That(root.GetProperty("@type").GetString()).IsEqualTo("Recipe");
        await Assert.That(root.GetProperty("name").GetString()).IsEqualTo(title);
        await Assert
            .That(root.GetProperty("recipeIngredient").EnumerateArray().Select(i => i.GetString()))
            .Contains(ingredient);
    }

    public async Task ShouldHoldTheRecipeAsync(string title, int recipes)
    {
        using var zip = new ZipArchive(new MemoryStream(_bytes));
        var slug = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-");
        await Assert
            .That(
                zip.Entries.Any(e =>
                    Regex.IsMatch(e.FullName, $"^recipes/{slug}-[0-9a-f]+\\.jsonld$")
                )
            )
            .IsTrue();
        using var manifest = JsonDocument.Parse(Read(zip.GetEntry("manifest.json")!));
        await Assert
            .That(manifest.RootElement.GetProperty("counts").GetProperty("recipes").GetInt32())
            .IsEqualTo(recipes);
    }

    private async Task TakeAsync(ILocator link)
    {
        await Expect(link).ToBeVisibleAsync();
        var download = await device.Page.RunAndWaitForDownloadAsync(() => link.ClickAsync());
        _fileName = download.SuggestedFilename;
        await using var stream = await download.CreateReadStreamAsync();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        _bytes = buffer.ToArray();
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
