using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>The sheet the recipe list's Filters button opens.</summary>
public sealed class FilterSheet(Device device)
{
    public ILocator Sheet => device.Page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Main)
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Filter") })
            .ClickAsync();
        await Expect(Sheet).ToBeVisibleAsync();
    }

    public async Task CloseAsync()
    {
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(Sheet).ToHaveCountAsync(0);
    }
}
