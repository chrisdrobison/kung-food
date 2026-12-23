using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>The ways to add a recipe from the recipe list: a menu, or buttons when the household has none.</summary>
public static class AddMenu
{
    public static async Task ChooseAsync(Device device, string way)
    {
        if (new Uri(device.Page.Url).AbsolutePath != "/recipes")
            await device
                .Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })
                .GetByRole(AriaRole.Link, new() { Name = "Recipes", Exact = true })
                .ClickAsync();
        var main = device.Page.GetByRole(AriaRole.Main);
        var menu = main.GetByRole(AriaRole.Button, new() { Name = "Add a recipe", Exact = true });
        var empty = main.GetByRole(AriaRole.Link, new() { Name = way, Exact = true });
        await Expect(menu.Or(empty)).ToBeVisibleAsync();
        if (await menu.CountAsync() > 0)
        {
            await menu.ClickAsync();
            await device
                .Page.GetByRole(AriaRole.Menuitem, new() { Name = way, Exact = true })
                .ClickAsync();
        }
        else
            await empty.ClickAsync();
    }
}
