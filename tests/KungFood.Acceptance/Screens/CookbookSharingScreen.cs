using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class CookbookSharingScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Dialog => device.Page.GetByRole(AriaRole.Dialog);

    public async Task<string> MakeALinkAsync(string? to = null)
    {
        await OpenTheSharePanelAsync();
        if (to is not null)
            await Dialog.Locator("label").Filter(new() { HasText = to }).ClickAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Make a link" }).ClickAsync();
        var link = Dialog.Locator("[data-cookbook-share-link]");
        await Expect(link).ToHaveValueAsync(new Regex("/cookbooks/join#"));
        return await link.InputValueAsync();
    }

    public async Task<string> TurnOnThePublicPageAsync()
    {
        await OpenTheSharePanelAsync();
        await Dialog.GetByRole(AriaRole.Checkbox, new() { Name = "Public page" }).ClickAsync();
        var link = Dialog.Locator("[data-public-page-link]");
        await Expect(link).ToHaveValueAsync(new Regex("/c/[A-Za-z0-9_-]{43}$"));
        return await link.InputValueAsync();
    }

    private async Task OpenTheSharePanelAsync()
    {
        await Expect(Main.Locator("[data-cookbook-name]")).ToBeVisibleAsync();
        var button = Main.Locator("[data-cookbook-share-open]");
        if (await button.IsVisibleAsync())
            await button.ClickAsync();
        else
            await MoreMenu.ChooseAsync(device, Main, "More for this cookbook", "Share");
    }

    public async Task OpenAsync(string link)
    {
        var address = new Uri(link);
        await device.Page.GotoAsync(address.PathAndQuery + address.Fragment);
    }

    public async Task AddToMyHouseholdAsync(string household)
    {
        var button = Main.GetByRole(AriaRole.Button, new() { Name = "Put it on your shelf" });
        await Expect(button).ToBeVisibleAsync();
        var choice = Main.GetByLabel("Household");
        if (await choice.IsVisibleAsync())
            await choice.SelectOptionAsync(new SelectOptionValue { Label = household });
        await button.ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/cookbooks/shared/[0-9a-f-]+$"));
    }

    public async Task ShouldShowTheCookbookFromAsync(string name, string household)
    {
        await Expect(Main.Locator("[data-cookbook-name]")).ToContainTextAsync(name);
        await Expect(Main.Locator("[data-shared-from]")).ToHaveTextAsync($"From {household}");
    }

    public async Task ShouldListAsync(string title) =>
        await Expect(Main.Locator("[data-shared-recipe]").Filter(new() { HasText = title }))
            .ToHaveCountAsync(1);

    public async Task OpenTheRecipeAsync(string title)
    {
        await Main.Locator("[data-shared-recipe]")
            .Filter(new() { HasText = title })
            .GetByRole(AriaRole.Link)
            .First.ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
    }

    public async Task StartEditingAsync()
    {
        await MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Edit the recipe");
        await Expect(device.Page).ToHaveURLAsync(new Regex("/recipes/[0-9a-f-]+/edit$"));
    }

    public async Task SaveTheEditAsync()
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await Expect(device.Page)
            .ToHaveURLAsync(new Regex("/cookbooks/shared/[0-9a-f-]+/recipes/[0-9a-f-]+$"));
    }

    public async Task ShouldShowTheRecipeFromAsync(string household) =>
        await Expect(Main.Locator("[data-shared-from]")).ToHaveTextAsync($"From {household}");

    public async Task SaveACopyAsync()
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Save to your recipes" }).ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/recipes/[0-9a-f-]+$"));
    }

    public async Task ShouldShowTheCopyFromAsync(string title, string household)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(Main.Locator("[data-recipe-copied-from]"))
            .ToHaveTextAsync($"Copied from {household}");
    }
}
