using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class SignInScreen(Device device)
{
    private ILocator Heading =>
        device.Page.GetByRole(AriaRole.Heading, new() { Name = "Sign in", Exact = true });

    public async Task OpenAsync() => await device.Page.GotoAsync("/");

    public async Task ShouldBeShownAsync() => await Expect(Heading).ToBeVisibleAsync();

    public async Task ChooseToCreateAnAccountAsync() =>
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Create an account" })
            .ClickAsync();

    public async Task ContinueWithGoogleAsync() =>
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Continue with Google" })
            .ClickAsync();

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
        await device.Page.GetByLabel("Password").FillAsync(password);
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Sign in with a password" })
            .ClickAsync();
    }
}
