using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class AccountMenu(Device device)
{
    private ILocator AccountLink =>
        device.Page.GetByRole(AriaRole.Link, new() { NameRegex = new("^(You|Your account)") });

    public async Task ShouldShowSignedInAsAsync(string name)
    {
        await ShowAccountLinkAsync();
        await Expect(AccountLink).ToHaveAccessibleNameAsync(new Regex($", {Regex.Escape(name)}$"));
    }

    public async Task OpenYourAccountAsync()
    {
        await ShowAccountLinkAsync();
        await AccountLink.ClickAsync();
    }

    public Task ShouldShowAccountPageAsync(string name) =>
        Expect(device.Page.GetByRole(AriaRole.Main)).ToContainTextAsync(name);

    /// <summary>A phone has the account link on Tonight only, so this goes there when the page has none.</summary>
    private async Task ShowAccountLinkAsync()
    {
        var navigation = device.Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });
        await Expect(navigation).ToBeVisibleAsync();
        if (await AccountLink.CountAsync() == 0)
            await navigation
                .GetByRole(AriaRole.Link, new() { Name = "Tonight", Exact = true })
                .ClickAsync();
        await Expect(AccountLink).ToBeVisibleAsync();
    }

    public async Task SignOutAsync()
    {
        await OpenYourAccountAsync();
        await device.Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
    }
}
