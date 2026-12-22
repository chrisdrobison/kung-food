using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PeopleScreen(Device device)
{
    private ILocator Section => device.Page.Locator("[data-eaters]");

    public async Task AddAsync(string name)
    {
        await Section.Locator("[data-eater-add-open]").ClickAsync();
        await Section.Locator("[data-eater-add-name]").FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => Section.Locator("[data-eater-add]").ClickAsync(),
            response =>
                response.Url.EndsWith("/eaters", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(FindRow(name)).ToBeVisibleAsync();
    }

    public async Task ShouldOfferFoodsAsync(string name)
    {
        await MoreMenu.OpenAsync(device, FindRow(name), $"More for {name}");
        await Expect(
                device.Page.GetByRole(
                    AriaRole.Menuitem,
                    new() { Name = $"Foods {name} does not eat", Exact = true }
                )
            )
            .ToBeVisibleAsync();
        await device.Page.Keyboard.PressAsync("Escape");
    }

    public async Task RemoveAsync(string name)
    {
        await MoreMenu.ChooseAsync(device, FindRow(name), $"More for {name}", "Remove");
        await device.Page.RunAndWaitForResponseAsync(
            () => device.Page.Locator("[data-eater-remove-yes]").ClickAsync(),
            response =>
                response.Request.Method == "DELETE"
                && response.Url.Contains("/eaters/", StringComparison.Ordinal)
        );
        await Expect(device.Page.Locator("[data-eater-remove-confirm]")).ToHaveCountAsync(0);
    }

    public async Task ShouldBeGoneAsync(string name)
    {
        await Expect(FindRow(name)).ToHaveCountAsync(0);
    }

    private ILocator FindRow(string name) =>
        Section
            .Locator("[data-eater]")
            .Filter(
                new()
                {
                    Has = device
                        .Page.Locator("[data-eater-name]")
                        .GetByText(name, new() { Exact = true }),
                }
            );
}
