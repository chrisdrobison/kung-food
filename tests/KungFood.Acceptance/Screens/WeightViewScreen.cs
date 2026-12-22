using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class WeightViewScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public async Task ChooseUnitsAsync(string label)
    {
        var units = Main.Locator("[data-units-menu]");
        await units.ClickAsync();
        await device
            .Page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = label, Exact = true })
            .ClickAsync();
        await Expect(units).ToHaveTextAsync(label);
    }

    public async Task SetServingsAsync(int servings)
    {
        var field = Main.GetByRole(AriaRole.Spinbutton, new() { Name = "Servings" });
        await field.FillAsync(servings.ToString());
        await field.BlurAsync();
        await Expect(field).ToHaveValueAsync(servings.ToString());
    }

    public async Task ShouldShowAsync(string ingredient, string amount, bool estimate)
    {
        var line = Main.Locator("[data-ingredient]").Filter(new() { HasText = ingredient });
        await Expect(line.Locator("[data-amount]")).ToHaveTextAsync(amount);
        await Expect(line.Locator("[data-weight-estimate]")).ToHaveCountAsync(estimate ? 1 : 0);
        if (estimate)
        {
            await Expect(line.Locator("[data-weight-estimate]"))
                .ToHaveAttributeAsync(
                    "aria-label",
                    $"about {amount[1..].Replace(" oz", " ounces")}, estimated"
                );
        }
    }

    public async Task ShouldExplainAsync(string note) =>
        await Expect(Main.Locator("[data-weight-note]")).ToHaveTextAsync(note);
}
