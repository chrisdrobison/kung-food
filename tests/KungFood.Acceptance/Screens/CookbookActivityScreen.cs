using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class CookbookActivityScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Sheet =>
        device.Page.GetByRole(AriaRole.Dialog).Locator("[data-activity-sheet]");

    private ILocator FindTile(string cookbook) =>
        Main.Locator("[data-cookbook-row]").Filter(new() { HasText = cookbook });

    public Task ShouldShowOnTheTileAsync(string cookbook, string text) =>
        Expect(FindTile(cookbook).Locator("[data-cookbook-row-new]")).ToHaveTextAsync(text);

    public Task ShouldShowNothingNewOnTheTileAsync(string cookbook) =>
        Expect(FindTile(cookbook).Locator("[data-cookbook-row-new]")).ToHaveCountAsync(0);

    public async Task OpenTheCookbookAsync(string cookbook)
    {
        await FindTile(cookbook).ClickAsync();
        await Expect(Main.Locator("[data-cookbook-name]")).ToContainTextAsync(cookbook);
    }

    public async Task OpenAsync()
    {
        await Main.Locator("[data-activity-open]").ClickAsync();
        await Expect(Sheet.Locator("[data-activity-entry]").First).ToBeVisibleAsync();
    }

    public async Task ShouldListAsNewAsync(
        string person,
        string household,
        string recipe,
        string comment
    )
    {
        var entry = Sheet.Locator("[data-activity-entry]").Filter(new() { HasText = comment });
        await Expect(entry).ToHaveCountAsync(1);
        await Expect(entry).ToContainTextAsync($"{person} commented on {recipe}");
        await Expect(entry).ToContainTextAsync(household);
        await Expect(entry.Locator("[data-activity-is-new]")).ToHaveCountAsync(1);
    }

    public async Task CloseAsync()
    {
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(device.Page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    public async Task GoBackToTheCookbooksAsync()
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = "Cookbooks", Exact = true })
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/cookbooks$"));
        await Expect(Main.GetByText("Loading cookbooks")).ToHaveCountAsync(0);
    }
}
