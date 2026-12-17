using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ImportBookmarkScreen(Device device)
{
    private const string Prefix = "javascript:";

    private string? _script;
    private IPage? _recipePage;

    public async Task TakeTheBookmarkAsync()
    {
        await device.Page.GotoAsync("/recipes/import");
        var link = device.Page.GetByRole(AriaRole.Link, new() { Name = "Import to Kung Food" });
        await Expect(link).ToBeVisibleAsync();
        var address = await link.GetAttributeAsync("href");
        _script = Uri.UnescapeDataString(address![Prefix.Length..]);
    }

    public async Task OpenThePageAsync(Uri address)
    {
        _recipePage = await device.NewPageAsync();
        await _recipePage.GotoAsync(address.AbsoluteUri);
    }

    // The saved address is run in the page the way a browser runs a bookmark, and the tab it opens becomes the one the person works in.
    public async Task PressAsync()
    {
        var opened = await _recipePage!.RunAndWaitForPopupAsync(() =>
            _recipePage.EvaluateAsync(_script!)
        );
        device.Use(opened);
    }

    public Task ShouldAskToImportAsync() =>
        Expect(device.Page.GetByRole(AriaRole.Heading, new() { Name = "Import this page?" }))
            .ToBeVisibleAsync();

    public Task ImportTheOpenPageAsync() =>
        device.Page.GetByRole(AriaRole.Button, new() { Name = "Import recipe" }).ClickAsync();
}
