using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PantryScreen(Device device)
{
    private ILocator Page => device.Page.Locator("[data-pantry-page]");

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Pantry", Exact = true })
            .Locator("visible=true")
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/pantry$"));
        await Expect(Page).ToBeVisibleAsync();
    }

    public async Task AddLocationAsync(string name)
    {
        await Page.GetByLabel("New location").FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => Page.Locator("[data-pantry-add-location]").ClickAsync(),
            response => response.Url.EndsWith("/pantry/locations", StringComparison.Ordinal)
        );
        await Expect(LocationOf(name)).ToBeVisibleAsync();
    }

    public async Task AddFoodAsync(string location, string search)
    {
        var section = LocationOf(location);
        await section.GetByLabel($"Add a food to {location}").FillAsync(search);
        var result = section.Locator("[data-pantry-food-result]").First;
        await Expect(result).ToBeVisibleAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => result.Locator("[data-pantry-add-food]").ClickAsync(),
            response => response.Url.EndsWith("/stock", StringComparison.Ordinal)
        );
    }

    public async Task ShouldShowAsync(string location, string foodId, string state) =>
        await Expect(
                LocationOf(location)
                    .Locator($"[data-pantry-stock][data-food-id='{foodId}'][data-state='{state}']")
            )
            .ToBeVisibleAsync();

    private ILocator LocationOf(string name) =>
        Page.Locator("[data-pantry-location]")
            .Filter(new() { Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = name }) });
}
