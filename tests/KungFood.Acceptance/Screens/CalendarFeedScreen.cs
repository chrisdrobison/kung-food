using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class CalendarFeedScreen(Device device)
{
    private string? _address;

    private ILocator Section => device.Page.Locator("[data-calendar-feed]");

    private async Task OpenAsync()
    {
        if (await Section.CountAsync() > 0)
            return;
        await device
            .Page.GetByRole(AriaRole.Button, new() { Name = "More for the plan" })
            .ClickAsync();
        await device.Page.Locator("[role='menuitem'][data-plan-calendar]").ClickAsync();
        await Expect(Section).ToBeVisibleAsync();
    }

    public async Task TurnOnAsync()
    {
        await OpenAsync();
        await Section.Locator("[data-calendar-turn-on]").ScrollIntoViewIfNeededAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => Section.Locator("[data-calendar-turn-on]").ClickAsync(),
            response =>
                response.Url.EndsWith("/calendar-feed", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        _address = await Section.Locator("[data-calendar-address]").InputValueAsync();
    }

    public async Task ShouldShowTheAddressOnceAsync()
    {
        await Expect(Section.Locator("[data-calendar-address]")).ToBeVisibleAsync();
        await Expect(Section.Locator("[data-calendar-shown-once]")).ToBeVisibleAsync();
        await Expect(Section.Locator("[data-calendar-subscribe]"))
            .ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("^webcal://"));
    }

    public async Task ShouldGiveACalendarWithTheMealAsync(string title)
    {
        var response = await device.Api.GetAsync(_address!);
        await Expect(response).ToBeOKAsync();
        var type = response.Headers["content-type"];
        if (type != "text/calendar; charset=utf-8")
            throw new Exception($"The feed was served as {type}.");
        var text = await response.TextAsync();
        if (!text.StartsWith("BEGIN:VCALENDAR\r\n", StringComparison.Ordinal))
            throw new Exception("The feed is not a calendar.");
        if (!text.Contains($"SUMMARY:{title}\r\n", StringComparison.Ordinal))
            throw new Exception($"The feed does not hold a meal called {title}.");
    }

    public async Task TurnOffAsync()
    {
        await Section.Locator("[data-calendar-off]").ClickAsync();
        var confirm = device.Page.GetByRole(AriaRole.Dialog).Locator("[data-calendar-off-yes]");
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.EndsWith("/calendar-feed", StringComparison.Ordinal)
                && response.Request.Method == "DELETE"
        );
    }

    public async Task ShouldBeOffAsync()
    {
        await Expect(Section).ToHaveAttributeAsync("data-state", "off");
        await Expect(Section.Locator("[data-calendar-turn-on]")).ToBeVisibleAsync();
    }

    public async Task ShouldFindNothingAtTheAddressAsync()
    {
        var response = await device.Api.GetAsync(_address!);
        if (response.Status != 404)
            throw new Exception($"The old address answered {response.Status}, not 404.");
    }
}
