using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class SignInScreen(Device device)
{
    private ILocator Heading =>
        device.Page.GetByRole(
            AriaRole.Heading,
            new() { NameRegex = new Regex("^(Sign in|Welcome back, .+)$") }
        );

    public async Task OpenAsync() => await device.Page.GotoAsync("/");

    public async Task ShouldBeShownAsync() => await Expect(Heading).ToBeVisibleAsync();

    public async Task ChooseToCreateAnAccountAsync() =>
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Create an account" })
            .ClickAsync();

    public async Task ContinueWithGoogleAsync()
    {
        var google = device.Page.GetByRole(AriaRole.Link, new() { Name = "Continue with Google" });
        var anotherWay = device.Page.GetByRole(
            AriaRole.Link,
            new() { Name = "Sign in another way" }
        );
        await Expect(google.Or(anotherWay).First).ToBeVisibleAsync();
        if (!await google.IsVisibleAsync())
            await anotherWay.ClickAsync();
        await google.ClickAsync();
    }

    public async Task SignInWithPasskeyAsync() =>
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Sign in with a passkey" })
            .ClickAsync();

    public async Task ChooseForgotPasswordAsync() =>
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Forgot password?" })
            .ClickAsync();

    public async Task ShouldSayPasswordChangedAsync() =>
        await Expect(device.Page.GetByRole(AriaRole.Status).GetByText("Password changed"))
            .ToBeVisibleAsync();

    public async Task SignInWithPasswordAsync(string email, string password)
    {
        await device.Page.GetByLabel("Email").FillAsync(email);
        await device.Page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true })
            .ClickAsync();
    }
}
