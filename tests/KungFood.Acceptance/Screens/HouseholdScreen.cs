using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class HouseholdScreen(Device device)
{
    private ILocator RowValue =>
        device.Page.Locator("[data-account-row='household'] [data-row-value]");

    public async Task RenameAsync(string name)
    {
        var panel = await AccountPanels.OpenAsync(device, "household");
        var field = panel.Locator("[data-household-name-input]");
        await field.FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => field.PressAsync("Enter"),
            response =>
                response.Request.Method == "PUT"
                && response.Url.Contains("/api/households/", StringComparison.Ordinal)
        );
        await AccountPanels.CloseAsync(device);
    }

    public async Task ShouldShowHouseholdNameAsync(string name) =>
        await Expect(RowValue).ToHaveTextAsync(name);

    public async Task ChooseHouseholdAsync(string name)
    {
        var panel = await AccountPanels.OpenAsync(device, "household");
        await panel
            .Locator("[data-household-choose]")
            .GetByRole(AriaRole.Radio, new() { Name = name, Exact = true })
            .ClickAsync();
        await Expect(RowValue).ToHaveTextAsync(name);
        await AccountPanels.CloseAsync(device);
    }
}
