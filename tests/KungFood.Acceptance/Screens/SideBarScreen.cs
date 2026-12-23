using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class SideBarScreen(Device device)
{
    private ILocator Nav => device.Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" });

    private ILocator Cookbooks =>
        Nav.GetByRole(AriaRole.List, new() { Name = "Cookbooks", Exact = true });

    private ILocator FindCookbookEntry(string cookbook) =>
        Cookbooks.GetByRole(
            AriaRole.Link,
            new() { NameRegex = new Regex($"^{Regex.Escape(cookbook)}, \\d+ recipes?$") }
        );

    public Task ChooseCookbookAsync(string cookbook) => FindCookbookEntry(cookbook).ClickAsync();

    public async Task ShouldCarryACookbookInTheAddressAsync() =>
        await Expect(device.Page).ToHaveURLAsync(new Regex("/recipes\\?cookbook=[0-9a-f-]{36}$"));

    public async Task ShouldMarkTheCookbookAsync(string cookbook)
    {
        await Expect(FindCookbookEntry(cookbook)).ToHaveAttributeAsync("aria-current", "true");
        await Expect(Cookbooks.Locator("[aria-current=true]")).ToHaveCountAsync(1);
    }

    public Task FirstRecipeShouldStartInTheTopFifthAsync() => FirstRecipeShouldStartWithinAsync(5);

    public Task FirstRecipeShouldStartInTheTopQuarterAsync() =>
        FirstRecipeShouldStartWithinAsync(4);

    /// <summary>Fails when the first recipe starts below the top share of the screen.</summary>
    private async Task FirstRecipeShouldStartWithinAsync(int share)
    {
        var first = device.Page.Locator("[data-recipe-list] li").First;
        await Expect(first).ToBeVisibleAsync();
        var top = (await first.BoundingBoxAsync())!.Y;
        var height = device.Page.ViewportSize!.Height;
        if (top > height / (double)share)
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
