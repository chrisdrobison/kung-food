using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PeopleScreen(Device device)
{
    private ILocator Section => device.Page.Locator("[data-eaters]");

    public async Task AddAsync(string name)
    {
        await AccountPanels.OpenAsync(device, "add");
        await device.Page.Locator("[data-eater-add-name]").FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => device.Page.Locator("[data-eater-add]").ClickAsync(),
            response =>
                response.Url.EndsWith("/eaters", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(FindRow(name)).ToBeVisibleAsync();
        await AccountPanels.CloseAsync(device);
    }

    public async Task ShouldOfferFoodsAsync(string name)
    {
        var panel = await AccountPanels.OpenPersonAsync(device, name);
        await Expect(panel.GetByLabel("Add a food")).ToBeVisibleAsync();
        await AccountPanels.CloseAsync(device);
    }

    public async Task RemoveAsync(string name)
    {
        await AccountPanels.OpenPersonAsync(device, name);
        await device.Page.Locator("[data-eater-remove]").ClickAsync();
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
