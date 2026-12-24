using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ForgotPasswordScreen(Device device)
{
    public async Task AskForALinkAsync(string email)
    {
        await Expect(device.Page.GetByRole(AriaRole.Heading, new() { Name = "Forgot password" }))
            .ToBeVisibleAsync();
        await device.Page.GetByLabel("Email").FillAsync(email);
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "Send reset link" })
            .ClickAsync();
    }

    public async Task ShouldSayToCheckEmailAsync() =>
        await Expect(device.Page.GetByRole(AriaRole.Heading, new() { Name = "Check your email" }))
            .ToBeVisibleAsync();
}
