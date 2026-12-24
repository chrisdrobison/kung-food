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

    public Task OpenYourAccountAsync() => new AccountMenu(device).OpenYourAccountAsync();

    public async Task DownloadRecipeAsync()
    {
        await MoreMenu.OpenAsync(device, Main, "More for this recipe");
        await TakeAsync(
            device.Page.GetByRole(AriaRole.Menuitem, new() { Name = "Download", Exact = true })
        );
    }

    public async Task DownloadEverythingAsync()
    {
        var panel = await AccountPanels.OpenAsync(device, "data");
        await TakeAsync(
            panel.GetByRole(AriaRole.Link, new() { Name = "Download everything", Exact = true })
        );
    }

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
        using var manifest = JsonDocument.Parse(ReadEntryBytes(zip.GetEntry("manifest.json")!));
        await Assert
            .That(manifest.RootElement.GetProperty("counts").GetProperty("recipes").GetInt32())
            .IsEqualTo(recipes);
    }

    public async Task BringInTheDownloadAsync(string? renamedTo)
    {
        var archive = renamedTo is null ? _bytes : RenameRecipeInArchive(_bytes, renamedTo);
        await AccountPanels.OpenAsync(device, "data");
        await device
            .Page.Locator("[data-bring-in-archive] input[type=file]")
            .SetInputFilesAsync(
                new FilePayload
                {
                    Name = _fileName,
                    MimeType = "application/zip",
                    Buffer = archive,
                }
            );
        await device.Page.Locator("[data-bring-in-archive-start]").ClickAsync();
    }

    public async Task ShouldSummariseAsync(string added, string alreadyHere)
    {
        var summary = device.Page.Locator("[data-archive-summary]");
        await Expect(summary).ToBeVisibleAsync(new() { Timeout = 60_000 });
        await Expect(summary).ToContainTextAsync(added);
        await Expect(summary).ToContainTextAsync(alreadyHere);
    }

    private static byte[] RenameRecipeInArchive(byte[] archive, string title)
    {
        using var input = new ZipArchive(new MemoryStream(archive));
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var entry in input.Entries.Where(e => !e.FullName.StartsWith("versions/")))
            {
                var bytes = ReadEntryBytes(entry);
                if (entry.FullName.StartsWith("recipes/"))
                    bytes = System.Text.Encoding.UTF8.GetBytes(
                        System
                            .Text.Encoding.UTF8.GetString(bytes)
                            .Replace("\"name\": \"Lentil soup\"", $"\"name\": \"{title}\"")
                    );
                using var stream = zip.CreateEntry(entry.FullName).Open();
                stream.Write(bytes);
            }
        return output.ToArray();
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

    private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
