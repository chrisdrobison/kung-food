using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class YourAccountScreen(Device device)
{
    private ILocator SignInMethods =>
        device.Page.GetByRole(AriaRole.Region, new() { Name = "Ways to sign in" });

    public async Task LinkGoogleAsync() =>
        await SignInMethods.GetByRole(AriaRole.Link, new() { Name = "Link Google" }).ClickAsync();

    public async Task ShouldShowGoogleLinkedAsync()
    {
        await Expect(SignInMethods).ToContainTextAsync("Linked");
        await Expect(
                device
                    .Page.GetByRole(AriaRole.Status)
                    .Filter(new() { HasText = "Google is linked" })
            )
            .ToBeVisibleAsync();
    }
}
