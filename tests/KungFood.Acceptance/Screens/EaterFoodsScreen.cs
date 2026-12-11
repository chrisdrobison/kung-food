using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class EaterFoodsScreen(Device device)
{
    private ILocator Section => device.Page.Locator("[data-eater-foods]");

    public async Task MarkAllergicAsync(string eater, string food)
    {
        var editor = Section
            .Locator("[data-eater-foods-editor]")
            .Filter(
                new() { Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = eater }) }
            );
        await editor.GetByLabel($"Find a food {eater} does not eat").FillAsync(food);
        var result = editor.Locator($"[data-eater-food-result][data-food='{food}']");
        await Expect(result).ToBeVisibleAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => result.Locator("[data-eater-food-add-allergy]").ClickAsync(),
            response =>
                response.Url.EndsWith("/foods", StringComparison.Ordinal)
                && response.Request.Method == "PUT"
        );
        await Expect(editor.Locator($"[data-eater-food][data-food='{food}'][data-kind='Allergy']"))
            .ToBeVisibleAsync();
    }
}
