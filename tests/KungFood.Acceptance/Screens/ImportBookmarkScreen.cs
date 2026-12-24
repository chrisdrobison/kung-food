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
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Add a button to your browser" })
            .ClickAsync();
        var link = device.Page.GetByRole(AriaRole.Link, new() { Name = "Send to Kung Food" });
        await Expect(link).ToBeVisibleAsync();
        var address = await link.GetAttributeAsync("href");
        _script = Uri.UnescapeDataString(address![Prefix.Length..]);
    }

    public async Task OpenThePageAsync(Uri address)
    {
        _recipePage = await device.OpenNewPageAsync();
        await _recipePage.GotoAsync(address.AbsoluteUri);
    }

    /// <summary>Runs the saved bookmark and switches to the tab it opens.</summary>
    public async Task PressBookmarkAsync()
    {
        var opened = await _recipePage!.RunAndWaitForPopupAsync(() =>
            _recipePage.EvaluateAsync(_script!)
        );
        device.SwitchToPage(opened);
    }

    public Task ShouldAskToImportAsync() =>
        Expect(device.Page.GetByRole(AriaRole.Heading, new() { Name = "Bring in this page?" }))
            .ToBeVisibleAsync();

    public Task ImportTheOpenPageAsync() =>
        device.Page.GetByRole(AriaRole.Button, new() { Name = "Get the recipe" }).ClickAsync();
}
