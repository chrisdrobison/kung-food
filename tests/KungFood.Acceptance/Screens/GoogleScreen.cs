using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>The stand-in for Google's account chooser page.</summary>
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
