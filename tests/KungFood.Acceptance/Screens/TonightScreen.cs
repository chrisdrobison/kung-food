using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class TonightScreen(Device device)
{
    private ILocator Header => device.Page.Locator("[data-tonight-header]");

    public Task OpenAsync() =>
        device
            .Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })
            .GetByRole(AriaRole.Link, new() { Name = "Tonight", Exact = true })
            .ClickAsync();

    public Task ShouldHaveDinnerAsync(string title) =>
        Expect(Header.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(title);

    public Task ShouldSayAsync(string words) => Expect(Header).ToContainTextAsync(words);

    public async Task SaveCookFromCookModeAsync()
    {
        await device.Page.Locator("[data-cook-mode] [data-cooked-this]").ClickAsync();
        await device.Page.Locator("[data-cook-log-save]").ClickAsync();
        await Expect(device.Page.Locator("[data-cook-log-form]")).ToHaveCountAsync(0);
    }
}
