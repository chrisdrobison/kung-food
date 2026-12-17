using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PublicPageScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public async Task OpenAsync(string link)
    {
        var address = new Uri(link);
        await device.Page.GotoAsync(address.PathAndQuery);
    }

    public async Task ShouldShowTheCookbookAsync(string name, params string[] recipes)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = name, Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(
                Main.GetByRole(AriaRole.Listitem).GetByRole(AriaRole.Heading, new() { Level = 2 })
            )
            .ToHaveTextAsync(recipes);
    }

    public async Task OpenTheRecipeAsync(string title)
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = title }).ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/c/[A-Za-z0-9_-]{43}/[0-9a-f-]{36}$"));
    }

    public async Task ShouldShowTheMethodAsync(string ingredient, string step)
    {
        await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = ingredient }))
            .ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = step }))
            .ToBeVisibleAsync();
    }
}
