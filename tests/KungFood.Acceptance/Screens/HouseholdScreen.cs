using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class HouseholdScreen(Device device)
{
    private ILocator Section => device.Page.Locator("[data-household]");

    public async Task RenameAsync(string name)
    {
        await Section.Locator("[data-household-rename]").ClickAsync();
        await Section.Locator("[data-household-name-input]").FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => Section.Locator("[data-household-save]").ClickAsync(),
            response =>
                response.Request.Method == "PUT"
                && response.Url.Contains("/api/households/", StringComparison.Ordinal)
        );
    }

    public async Task ShouldShowHouseholdNameAsync(string name) =>
        await Expect(Section.Locator("[data-household-name]")).ToHaveTextAsync(name);

    public async Task ChooseHouseholdAsync(string name) =>
        await Section
            .Locator("[data-household-choose] select")
            .SelectOptionAsync(new SelectOptionValue { Label = name });

    public async Task ShouldOfferNoChoiceAsync() =>
        await Expect(Section.Locator("[data-household-choose]")).ToHaveCountAsync(0);
}
