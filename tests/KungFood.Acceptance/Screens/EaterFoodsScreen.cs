using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class EaterFoodsScreen(Device device)
{
    public async Task MarkAllergicAsync(string eater, string food)
    {
        await MoreMenu.ChooseAsync(
            device,
            device.Page.Locator("[data-eaters]"),
            $"More for {eater}",
            $"Foods {eater} does not eat"
        );
        var dialog = device.Page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel($"Find a food {eater} does not eat").FillAsync(food);
        var result = dialog.Locator($"[data-eater-food-result][data-food='{food}']");
        await Expect(result).ToBeVisibleAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => result.Locator("[data-eater-food-add-allergy]").ClickAsync(),
            response =>
                response.Url.EndsWith("/foods", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(dialog.Locator($"[data-eater-food][data-food='{food}'][data-kind='Allergy']"))
            .ToBeVisibleAsync();
        await dialog.Locator("[data-eater-foods-close]").ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }
}
