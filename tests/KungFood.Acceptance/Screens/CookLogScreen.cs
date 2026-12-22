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
        await Main.Locator("[data-cooked-this]").ClickAsync();
        await Expect(Form.Locator("[data-verdict-eater]")).ToHaveCountAsync(2);
        await SaveVerdictsAsync(lovedBy, refusedBy);
    }

    public async Task OpenFormAsync() => await Main.Locator("[data-cooked-this]").ClickAsync();

    public async Task ShouldHaveARowForAsync(string eater) =>
        await Expect(FindVerdictGroup(eater)).ToBeVisibleAsync();

    public async Task CloseFormAsync()
    {
        await Form.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(Form).ToHaveCountAsync(0);
    }

    public async Task SaveVerdictsAsync(string lovedBy, string refusedBy)
    {
        await FindVerdictGroup(lovedBy).SelectOptionAsync("Loved");
        await FindVerdictGroup(refusedBy).SelectOptionAsync("Refused");
        await Form.Locator("[data-cook-log-save]").ClickAsync();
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
        var summary = Main.Locator("[data-cook-log-summary]");
        await Expect(summary.Locator("[data-cook-count]")).ToHaveTextAsync("Cooked once");
        await Expect(Main.Locator("[data-recipe-facts] [data-fact='cooked']"))
            .ToContainTextAsync("Cooked today");
    }

    public async Task ShouldShowTheLatestVerdictAsync(string eater, string verdict) =>
        await Expect(
                Main.Locator("[data-latest-verdict]")
                    .Filter(
                        new()
                        {
                            HasTextRegex = new Regex(
                                $"^\\s*{Regex.Escape($"{eater}: {verdict}")}\\s*$"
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
        Form.GetByRole(AriaRole.Group, new() { Name = eater, Exact = true })
            .GetByRole(AriaRole.Combobox);
}
