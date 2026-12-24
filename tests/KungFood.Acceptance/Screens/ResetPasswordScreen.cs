using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ResetPasswordScreen(Device device)
{
    public async Task OpenAsync(string link) => await device.Page.GotoAsync(link);

    public async Task ChooseNewPasswordAsync(string password)
    {
        await Expect(device.Page.GetByRole(AriaRole.Heading, new() { Name = "Set a new password" }))
            .ToBeVisibleAsync();
        await device.Page.GetByLabel("New password", new() { Exact = true }).FillAsync(password);
        await device.Page.GetByRole(AriaRole.Button, new() { Name = "Save password" }).ClickAsync();
    }
}
