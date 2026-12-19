using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class WeightViewScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public async Task ChooseUnitsAsync(string label)
    {
        var option = device
            .Page.Locator("[role=radiogroup][aria-label=Units] label")
            .Filter(new() { HasText = label });
        await option.ClickAsync();
        await Expect(option.GetByRole(AriaRole.Radio)).ToHaveAttributeAsync("aria-checked", "true");
    }

    public async Task ChooseWeightUnitAsync(string label)
    {
        var option = device
            .Page.Locator("[role=radiogroup][aria-label='Weight in'] label")
            .Filter(new() { HasText = label });
        await option.ClickAsync();
        await Expect(option.GetByRole(AriaRole.Radio)).ToHaveAttributeAsync("aria-checked", "true");
    }

    public async Task SetServingsAsync(int servings)
    {
        var field = Main.GetByLabel("Servings");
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

    public async Task ShouldExplainAsync(string note)
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "About estimated weights" })
            .ClickAsync();
        await Expect(device.Page.Locator("[data-weight-note]")).ToHaveTextAsync(note);
    }
}
