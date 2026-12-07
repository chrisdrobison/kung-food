using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

// Google's own page, where the person says which Google account is signing in. Here it is the stand-in's page.
public sealed class GoogleScreen(Device device)
{
    public async Task ChooseAccountAsync(string email, string name)
    {
        await Expect(device.Page.GetByRole(AriaRole.Heading, new() { Name = "Stand-in Google" }))
            .ToBeVisibleAsync();
        await device.Page.GetByLabel("Email", new() { Exact = true }).FillAsync(email);
        await device.Page.GetByLabel("Name", new() { Exact = true }).FillAsync(name);
        await device.Page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();
    }
}
