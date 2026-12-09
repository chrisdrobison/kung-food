using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class AccountMenu(Device device)
{
    private ILocator AccountLink =>
        device.Page.GetByRole(AriaRole.Link, new() { NameRegex = new("^(You|Your account)") });

    public async Task ShouldShowSignedInAsAsync(string name) =>
        await Expect(AccountLink).ToHaveAccessibleNameAsync(new Regex($", {Regex.Escape(name)}$"));

    public async Task OpenYourAccountAsync() => await AccountLink.ClickAsync();

    public async Task SignOutAsync()
    {
        await OpenYourAccountAsync();
        await device.Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
    }
}
