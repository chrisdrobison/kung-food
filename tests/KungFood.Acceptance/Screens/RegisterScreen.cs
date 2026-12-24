using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RegisterScreen(Device device)
{
    public async Task CreateAccountAsync(string email, string name)
    {
        await Expect(
                device.Page.GetByRole(AriaRole.Heading, new() { Name = "Create your account" })
            )
            .ToBeVisibleAsync();
        await device.Page.GetByLabel("Email").FillAsync(email);
        await device.Page.GetByLabel("Your name").FillAsync(name);
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Create it with a passkey" })
            .ClickAsync();
    }

    public async Task CreateAccountWithPasswordAsync(string email, string name, string password)
    {
        await Expect(
                device.Page.GetByRole(AriaRole.Heading, new() { Name = "Create your account" })
            )
            .ToBeVisibleAsync();
        await device.Page.GetByLabel("Email").FillAsync(email);
        await device.Page.GetByLabel("Your name").FillAsync(name);
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Use a password instead" })
            .ClickAsync();
        await device.Page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Create account", Exact = true })
            .ClickAsync();
    }
}
