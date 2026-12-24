using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>Opens and closes the side panels of the account page.</summary>
public static class AccountPanels
{
    /// <summary>Presses the person or row that opens a panel, unless that panel is open already.</summary>
    public static async Task<ILocator> OpenAsync(Device device, string key)
    {
        var panel = device.Page.Locator($"[data-account-panel][data-panel='{key}']");
        if (await panel.CountAsync() == 0)
            await device.Page.Locator($"[data-account-opens='{key}']").ClickAsync();
        await Expect(panel).ToBeVisibleAsync();
        return panel;
    }

    public static async Task<ILocator> OpenPersonAsync(Device device, string name)
    {
        var person = device
            .Page.Locator("[data-eaters] [data-eater]")
            .Filter(
                new()
                {
                    Has = device
                        .Page.Locator("[data-eater-name]")
                        .GetByText(name, new() { Exact = true }),
                }
            );
        var key = await person.GetAttributeAsync("data-account-opens");
        return await OpenAsync(device, key!);
    }

    public static async Task CloseAsync(Device device)
    {
        await device.Page.Locator("[data-panel-done]").ClickAsync();
        await Expect(device.Page.Locator("[data-account-panel]")).ToHaveCountAsync(0);
    }
}
