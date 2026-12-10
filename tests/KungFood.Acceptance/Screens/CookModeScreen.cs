using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class CookModeScreen(Device device)
{
    private ILocator Page => device.Page.Locator("[data-cook-mode]");

    private ILocator Heading => Page.Locator("[data-cook-heading]");

    public async Task ScaleAsync(string label)
    {
        var option = device
            .Page.Locator("[role=radiogroup][aria-label=Scale] label")
            .Filter(new() { HasText = label });
        await option.ClickAsync();
        await Expect(option.GetByRole(AriaRole.Radio)).ToHaveAttributeAsync("aria-checked", "true");
    }

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Main)
            .GetByRole(AriaRole.Link, new() { Name = "Cook", Exact = true })
            .ClickAsync();
        await Expect(Heading).ToBeVisibleAsync();
    }

    public async Task GoToNextAsync(int times)
    {
        for (var i = 0; i < times; i++)
        {
            var before = await Heading.InnerTextAsync();
            await Page.GetByRole(AriaRole.Button, new() { Name = "Next", Exact = true })
                .ClickAsync();
            await Expect(Heading).Not.ToHaveTextAsync(before);
        }
    }

    public Task ShouldBeAtAsync(int step, int total) =>
        Expect(Heading).ToHaveTextAsync($"Step {step} of {total}");

    public async Task ShouldListAsync(string ingredient, string amount)
    {
        var line = Page.Locator("[data-step-ingredient]").Filter(new() { HasText = ingredient });
        await Expect(line).ToBeVisibleAsync();
        await Expect(line.Locator("[data-amount]")).ToHaveTextAsync(amount);
    }

    public async Task TickAsync(string ingredient)
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ingredients", Exact = true })
            .ClickAsync();
        var box = Page.GetByRole(
            AriaRole.Checkbox,
            new() { NameRegex = new Regex(Regex.Escape(ingredient)) }
        );
        await box.CheckAsync();
        await Expect(box).ToBeCheckedAsync();
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(Page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    public async Task LeaveAsync()
    {
        await Page.GetByRole(AriaRole.Link, new() { Name = "Close", Exact = true }).ClickAsync();
        await Expect(Page).ToHaveCountAsync(0);
    }

    public async Task FinishAsync()
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Finish", Exact = true }).ClickAsync();
        await Expect(Page).ToHaveCountAsync(0);
    }

    public async Task ShouldHaveTickedAsync(string ingredient)
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Ingredients", Exact = true })
            .ClickAsync();
        await Expect(
                Page.GetByRole(
                    AriaRole.Checkbox,
                    new() { NameRegex = new Regex(Regex.Escape(ingredient)) }
                )
            )
            .ToBeCheckedAsync();
        await device.Page.Keyboard.PressAsync("Escape");
    }
}
