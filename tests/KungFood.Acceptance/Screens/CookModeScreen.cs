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
        await device.Page.Locator("[data-scale-menu]").ClickAsync();
        await device
            .Page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = label, Exact = true })
            .ClickAsync();
        await Expect(device.Page.Locator("[data-scale-words]")).ToContainTextAsync(label);
    }

    public async Task ChangeScaleAsync(string label)
    {
        var scale = Page.Locator("[data-scale-button]");
        await scale.ClickAsync();
        var option = Page.Locator("[role=radiogroup][aria-label=Scale] label")
            .Filter(new() { HasText = label });
        await option.ClickAsync();
        await Expect(option.GetByRole(AriaRole.Radio)).ToHaveAttributeAsync("aria-checked", "true");
        await scale.ClickAsync();
        await Expect(scale).ToHaveAttributeAsync("aria-expanded", "false");
    }

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Main)
            .GetByRole(AriaRole.Link, new() { Name = "Start cooking", Exact = true })
            .ClickAsync();
        await Expect(Heading).ToBeVisibleAsync();
    }

    public async Task StartCookingAsync()
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Start cooking", Exact = true })
            .ClickAsync();
        await Expect(Heading).ToContainTextAsync("Step 1 of");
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

    public Task ShouldBeAtStepAsync(int step, int total) =>
        Expect(Heading).ToHaveTextAsync($"Step {step} of {total}");

    public async Task ShouldListAsync(string ingredient, string amount)
    {
        var line = Page.Locator("[data-cook-ingredient][data-in-step]")
            .Filter(new() { HasText = ingredient });
        await Expect(line).ToBeVisibleAsync();
        await Expect(line.Locator("[data-amount]")).ToHaveTextAsync(amount);
    }

    private ILocator FindTickBox(string ingredient) =>
        Page.Locator("[data-cook-ingredient]")
            .GetByRole(
                AriaRole.Checkbox,
                new() { NameRegex = new Regex(Regex.Escape(ingredient)) }
            );

    public async Task TickAsync(string ingredient)
    {
        var box = FindTickBox(ingredient);
        await box.CheckAsync();
        await Expect(box).ToBeCheckedAsync();
    }

    private ILocator FindTimer(string name) =>
        Page.Locator($"[data-timer-id][aria-label='{name} timer']");

    public async Task StartTimerAsync(string label)
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true }).ClickAsync();
        await Expect(Page.Locator("[data-cook-timer]")).ToBeVisibleAsync();
    }

    public async Task GoToTimerAsync(string name)
    {
        await FindTimer(name)
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("go to step") })
            .ClickAsync();
        await Expect(Page.Locator("[data-cook-timer]")).ToBeVisibleAsync();
    }

    public Task ShouldCountDownAsync(string name, int minutes) =>
        Expect(FindTimer(name).Locator("[data-timer-clock]"))
            .ToHaveTextAsync(new Regex($"^({minutes}|{minutes - 1}):\\d\\d$"));

    public async Task PauseTimerAsync(string name)
    {
        await FindTimer(name)
            .GetByRole(AriaRole.Button, new() { Name = $"Pause {name} timer" })
            .ClickAsync();
        await Expect(FindTimer(name)).ToHaveAttributeAsync("data-timer-state", "paused");
    }

    public Task ShouldBePausedAsync(string name) =>
        Expect(FindTimer(name)).ToHaveAttributeAsync("data-timer-state", "paused");

    public async Task CancelTimerAsync(string name)
    {
        await FindTimer(name)
            .GetByRole(AriaRole.Button, new() { Name = $"Cancel {name} timer" })
            .ClickAsync();
        await Expect(Page.Locator("[data-timer-id]")).ToHaveCountAsync(0);
    }

    public async Task LeaveAsync()
    {
        await Page.GetByRole(AriaRole.Link, new() { Name = "Close cook mode", Exact = true })
            .ClickAsync();
        await Expect(Page).ToHaveCountAsync(0);
    }

    public async Task FinishAsync()
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Finish", Exact = true }).ClickAsync();
        await Expect(Heading).ToHaveTextAsync("How was it?");
    }

    public async Task ChooseLaterAsync()
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = "Later", Exact = true }).ClickAsync();
        await Expect(Page).ToHaveCountAsync(0);
    }

    public Task ShouldHaveTickedAsync(string ingredient) =>
        Expect(FindTickBox(ingredient)).ToBeCheckedAsync();
}
