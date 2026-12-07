using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

// Where a signed-in person lands today: the recipes page inside the app shell.
public sealed class HomeScreen(Device device)
{
    public async Task ShouldBeShownAsync()
    {
        await Expect(device.Page).ToHaveURLAsync(new Regex("/recipes$"));
        await Expect(
                device.Page.GetByRole(AriaRole.Heading, new() { Name = "Recipes", Exact = true })
            )
            .ToBeVisibleAsync();
        await Expect(device.Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" }))
            .ToBeVisibleAsync();
    }
}
