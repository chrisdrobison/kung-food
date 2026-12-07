using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class AccountMenu(Device device)
{
    private ILocator Menu => device.Page.GetByRole(AriaRole.Region, new() { Name = "Account" });

    public async Task ShouldShowSignedInAsAsync(string name) =>
        await Expect(Menu).ToContainTextAsync($"Signed in as {name}");

    public async Task OpenYourAccountAsync() =>
        await Menu.GetByRole(AriaRole.Link, new() { Name = "Your account" }).ClickAsync();

    public async Task SignOutAsync() =>
        await Menu.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
}
