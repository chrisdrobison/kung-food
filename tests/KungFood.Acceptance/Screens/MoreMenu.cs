using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>The "More for ..." menus that hold the less used actions of a recipe, a cookbook or a line.</summary>
public static class MoreMenu
{
    public static async Task OpenAsync(Device device, ILocator scope, string menu)
    {
        await scope.GetByRole(AriaRole.Button, new() { Name = menu, Exact = true }).ClickAsync();
        await Expect(device.Page.GetByRole(AriaRole.Menu)).ToBeVisibleAsync();
    }

    public static async Task ChooseAsync(Device device, ILocator scope, string menu, string item)
    {
        await OpenAsync(device, scope, menu);
        await device
            .Page.GetByRole(AriaRole.Menuitem, new() { Name = item, Exact = true })
            .ClickAsync();
    }
}
