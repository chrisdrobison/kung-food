using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class YourAccountScreen(Device device)
{
    private Task<ILocator> OpenSignInMethodsAsync() => AccountPanels.OpenAsync(device, "sign-in");

    public async Task LinkGoogleAsync()
    {
        var methods = await OpenSignInMethodsAsync();
        await methods.GetByRole(AriaRole.Link, new() { Name = "Link Google" }).ClickAsync();
    }

    public async Task RemoveGoogleAsync()
    {
        var methods = await OpenSignInMethodsAsync();
        await methods.Locator("[data-google-remove]").ClickAsync();
        await device.Page.Locator("[data-google-confirm]").ClickAsync();
    }

    public async Task ShouldOfferToLinkGoogleAsync()
    {
        var methods = await OpenSignInMethodsAsync();
        await Expect(methods.GetByRole(AriaRole.Link, new() { Name = "Link Google" }))
            .ToBeVisibleAsync();
        await AccountPanels.CloseAsync(device);
    }

    public async Task ShouldShowGoogleLinkedAsync()
    {
        await Toasts.ShouldSayAsync(device, "Google is linked.");
        var methods = await OpenSignInMethodsAsync();
        await Expect(methods).ToContainTextAsync("Linked");
        await AccountPanels.CloseAsync(device);
    }
}
