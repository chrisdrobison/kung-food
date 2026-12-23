using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class CookLogScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Form => device.Page.Locator("[data-cook-log-form]");

    public async Task RecordCookAsync(string lovedBy, string refusedBy)
    {
        await OpenFormAsync();
        await Expect(Form.Locator("[data-verdict-eater]")).ToHaveCountAsync(2);
        await SaveVerdictsAsync(lovedBy, refusedBy);
    }

    public Task OpenFormAsync() =>
        MoreMenu.ChooseAsync(device, Main, "More for this recipe", "I cooked this");

    public async Task ShouldHaveARowForAsync(string eater) =>
        await Expect(FindVerdictGroup(eater)).ToBeVisibleAsync();

    public async Task CloseFormAsync()
    {
        await device.Page.Locator("[data-cook-log-cancel]").ClickAsync();
        await Expect(Form).ToHaveCountAsync(0);
    }

    public async Task SaveVerdictsAsync(string lovedBy, string refusedBy)
    {
        await PressVerdictAsync(lovedBy, "Loved");
        await PressVerdictAsync(refusedBy, "Refused");
        await device.Page.Locator("[data-cook-log-save]").ClickAsync();
        await Expect(Form).ToHaveCountAsync(0);
    }

    public async Task ShouldShowTheFormFilledInAsync(string date, string first, string second)
    {
        await Expect(Form.Locator("input[name='cooked-on']")).ToHaveValueAsync(date);
        await Expect(Form.Locator("input[name='cook-scale']")).ToHaveValueAsync("1");
        await Expect(Form.Locator("[data-verdict-eater]")).ToHaveCountAsync(2);
        await Expect(FindVerdictGroup(first)).ToBeVisibleAsync();
        await Expect(FindVerdictGroup(second)).ToBeVisibleAsync();
    }

    public async Task ShouldSayCookedOnceTodayAsync()
    {
        await Expect(Main.Locator("[data-verdict-line] [data-cook-count]"))
            .ToHaveTextAsync("Cooked once");
        await Expect(Main.Locator("[data-recipe-facts] [data-fact='cooked'] dd"))
            .ToHaveTextAsync("today");
    }

    public async Task ShouldShowTheLatestVerdictAsync(string eater, string verdict) =>
        await Expect(
                Main.Locator("[data-latest-verdict]")
                    .Filter(
                        new()
                        {
                            HasTextRegex = new Regex(
                                $"{Regex.Escape($"{eater} {verdict.ToLowerInvariant()} it")}\\s*$"
                            ),
                        }
                    )
            )
            .ToHaveCountAsync(1);

    public async Task ShouldShowOnTheListAsync(string title) =>
        await Expect(
                Main.Locator("[data-recipe-list] li")
                    .Filter(new() { Has = device.Page.GetByText(title) })
                    .Locator("[data-recipe-line]")
            )
            .ToHaveTextAsync("Cooked today");

    private ILocator FindVerdictGroup(string eater) =>
        Form.GetByRole(AriaRole.Group, new() { Name = eater, Exact = true });

    private Task PressVerdictAsync(string eater, string verdict) =>
        FindVerdictGroup(eater)
            .GetByRole(AriaRole.Button, new() { Name = $"{eater}: {verdict}", Exact = true })
            .ClickAsync();
}
