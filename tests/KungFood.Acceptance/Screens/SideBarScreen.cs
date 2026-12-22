using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class SideBarScreen(Device device)
{
    private ILocator Nav => device.Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });

    private ILocator Tags => Nav.GetByRole(AriaRole.List, new() { Name = "Tags", Exact = true });

    private ILocator FindTagEntry(string tag) =>
        Tags.GetByRole(
            AriaRole.Link,
            new() { NameRegex = new Regex($"^{Regex.Escape(tag)}, \\d+ recipes?$") }
        );

    public Task ChooseTagAsync(string tag) => FindTagEntry(tag).ClickAsync();

    public async Task ShouldCarryTheTagInTheAddressAsync(string tag) =>
        await Expect(device.Page).ToHaveURLAsync(new Regex($"/recipes\\?tag={Regex.Escape(tag)}$"));

    public async Task ShouldMarkTheTagAsync(string tag)
    {
        await Expect(FindTagEntry(tag)).ToHaveAttributeAsync("aria-current", "true");
        await Expect(Tags.Locator("[aria-current=true]")).ToHaveCountAsync(1);
    }

    public async Task FirstRecipeShouldStartInTheTopFifthAsync()
    {
        var first = device.Page.Locator("[data-recipe-list] li").First;
        await Expect(first).ToBeVisibleAsync();
        var top = (await first.BoundingBoxAsync())!.Y;
        var height = device.Page.ViewportSize!.Height;
        if (top > height / 5.0)
            throw new Exception($"The first recipe starts {top} px down a {height} px screen");
    }

    public async Task ChipRowShouldScrollSidewaysAsync()
    {
        var row = device.Page.GetByRole(AriaRole.Group, new() { Name = "Cookbooks and tags" });
        await Expect(row).ToBeVisibleAsync();
        var overflows = await row.EvaluateAsync<bool>(
            "row => row.scrollWidth > row.clientWidth && getComputedStyle(row).overflowX === 'auto'"
        );
        if (!overflows)
            throw new Exception("The chip row does not scroll sideways");
    }

    public async Task PageShouldNotScrollSidewaysAsync()
    {
        var scrolls = await device.Page.EvaluateAsync<bool>(
            "document.documentElement.scrollWidth > window.innerWidth"
        );
        if (scrolls)
            throw new Exception("The page scrolls sideways");
    }
}
