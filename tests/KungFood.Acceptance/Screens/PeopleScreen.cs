using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PeopleScreen(Device device)
{
    private ILocator Section => device.Page.Locator("[data-eaters]");

    private ILocator FoodsSection => device.Page.Locator("[data-eater-foods]");

    public async Task AddAsync(string name)
    {
        await Section.Locator("[data-eater-add-name]").FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => Section.Locator("[data-eater-add]").ClickAsync(),
            response =>
                response.Url.EndsWith("/eaters", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Row(name)).ToBeVisibleAsync();
    }

    public async Task ShouldBeListedUnderFoodsAsync(string name) =>
        await Expect(
                FoodsSection
                    .Locator("[data-eater-foods-editor]")
                    .Filter(
                        new()
                        {
                            Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = name }),
                        }
                    )
            )
            .ToBeVisibleAsync();

    public async Task RemoveAsync(string name)
    {
        await Row(name).Locator("[data-eater-remove]").ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => device.Page.Locator("[data-eater-remove-yes]").ClickAsync(),
            response =>
                response.Request.Method == "DELETE"
                && response.Url.Contains("/eaters/", StringComparison.Ordinal)
        );
        await Expect(device.Page.Locator("[data-eater-remove-confirm]")).ToHaveCountAsync(0);
    }

    public async Task ShouldBeGoneAsync(string name)
    {
        await Expect(Row(name)).ToHaveCountAsync(0);
        await Expect(
                FoodsSection
                    .Locator("[data-eater-foods-editor]")
                    .Filter(
                        new()
                        {
                            Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = name }),
                        }
                    )
            )
            .ToHaveCountAsync(0);
    }

    private ILocator Row(string name) =>
        Section
            .Locator("[data-eater]")
            .Filter(
                new()
                {
                    Has = device
                        .Page.Locator("[data-eater-name]")
                        .GetByText(name, new() { Exact = true }),
                }
            );
}
