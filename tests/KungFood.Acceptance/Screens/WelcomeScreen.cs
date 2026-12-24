using KungFood.Acceptance.Support;
using Microsoft.Playwright;

namespace KungFood.Acceptance.Screens;

public sealed class WelcomeScreen(Device device)
{
    public async Task ChooseToLookAroundAsync() =>
        await device.Page.GetByRole(AriaRole.Button, new() { Name = "Look around" }).ClickAsync();
}
