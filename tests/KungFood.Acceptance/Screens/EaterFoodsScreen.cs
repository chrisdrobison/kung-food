using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class EaterFoodsScreen(Device device)
{
    public async Task MarkAllergicAsync(string eater, string food)
    {
        var panel = await AccountPanels.OpenPersonAsync(device, eater);
        await panel.GetByLabel("Add a food").FillAsync(food);
        var result = panel.Locator($"[data-eater-food-result][data-food='{food}']");
        await Expect(result).ToBeVisibleAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => result.Locator("[data-eater-food-add-allergy]").ClickAsync(),
            response =>
                response.Url.EndsWith("/foods", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(panel.Locator($"[data-eater-food][data-food='{food}'][data-kind='Allergy']"))
            .ToBeVisibleAsync();
        await AccountPanels.CloseAsync(device);
    }
}
