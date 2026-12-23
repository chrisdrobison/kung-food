using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>Tonight, the page where a signed-in person lands.</summary>
public sealed class HomeScreen(Device device)
{
    public async Task ShouldBeShownAsync()
    {
        await Expect(device.Page).ToHaveURLAsync(new Regex("^https?://[^/]+/$"));
        await Expect(
                device
                    .Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })
                    .GetByRole(AriaRole.Link, new() { Name = "Tonight", Exact = true })
            )
            .ToHaveAttributeAsync("aria-current", "page");
    }
}
