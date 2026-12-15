using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ShoppingScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Dialog => device.Page.GetByRole(AriaRole.Dialog);

    private ILocator Page => device.Page.Locator("[data-shopping-page]");

    public async Task AddTheOpenRecipeAsync()
    {
        await Main.Locator("[data-add-to-shopping]").ClickAsync();
        await Dialog.Locator("[data-add-to-shopping-confirm]").ClickAsync();
        await Expect(device.Page.Locator("[data-add-to-shopping-done]")).ToBeVisibleAsync();
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Shopping", Exact = true })
            .Locator("visible=true")
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/shopping$"));
        await Expect(Page).ToBeVisibleAsync();
    }

    public async Task ShouldHaveOneItemAsync(
        string foodId,
        string amount,
        string firstRecipe,
        string secondRecipe
    )
    {
        await Expect(Page.Locator("[data-shopping-item]")).ToHaveCountAsync(1);
        var item = ItemOf(foodId);
        await Expect(item.Locator("[data-shopping-amount]")).ToHaveTextAsync(amount);
        await Expect(item.Locator("[data-shopping-recipes]")).ToContainTextAsync(firstRecipe);
        await Expect(item.Locator("[data-shopping-recipes]")).ToContainTextAsync(secondRecipe);
    }

    public async Task TickAsync(string foodId)
    {
        var box = ItemOf(foodId).Locator("[data-shopping-check] [role=checkbox]");
        await device.Page.RunAndWaitForResponseAsync(
            () => box.CheckAsync(),
            response => response.Url.EndsWith("/checked", StringComparison.Ordinal)
        );
        await Expect(box).ToBeCheckedAsync();
    }

    public async Task PutCheckedInPantryAsync()
    {
        await Page.Locator("[data-shopping-put-in-pantry]").ClickAsync();
        var confirm = Dialog.Locator("[data-pantry-put-confirm]");
        await Expect(confirm).ToBeVisibleAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.EndsWith("/pantry/stock", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await Expect(Page.Locator("[data-shopping-pantry-notice]")).ToBeVisibleAsync();
    }

    public async Task ShouldBeTickedAsync(string foodId) =>
        await Expect(ItemOf(foodId).Locator("[data-shopping-check] [role=checkbox]"))
            .ToBeCheckedAsync();

    public async Task AddItemAsync(string text)
    {
        await device.Page.GetByLabel("Add an item").FillAsync(text);
        await device.Page.RunAndWaitForResponseAsync(
            () =>
                Page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync(),
            response =>
                response.Url.EndsWith("/shopping-list/items", StringComparison.Ordinal)
                && response.Request.Method == "POST"
        );
        await ShouldShowItemAsync(text);
    }

    public async Task AddItemWithoutAConnectionAsync(string text)
    {
        await device.Page.GetByLabel("Add an item").FillAsync(text);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        await ShouldShowItemAsync(text);
    }

    public async Task TickWithoutAConnectionAsync(string foodId)
    {
        var box = ItemOf(foodId).Locator("[data-shopping-check] [role=checkbox]");
        await box.CheckAsync();
        await Expect(box).ToBeCheckedAsync();
    }

    public async Task ShouldSayChangesAreWaitingAsync(int count) =>
        await Expect(Page.Locator("[data-shopping-waiting]"))
            .ToHaveAttributeAsync("data-count", count.ToString());

    public async Task ShouldHaveNoChangesWaitingAsync() =>
        await Expect(Page.Locator("[data-shopping-waiting]")).ToHaveCountAsync(0);

    public async Task ReopenAsync()
    {
        await device.Page.ReloadAsync();
        await Expect(Page).ToBeVisibleAsync();
    }

    public async Task ShouldShowItemAsync(string text) =>
        await Expect(Page.Locator("[data-shopping-item]").Filter(new() { HasText = text }))
            .ToBeVisibleAsync();

    // A reload makes a new document, which loses this marker.
    public async Task MarkThePageAsync() =>
        await device.Page.EvaluateAsync("document.documentElement.keptOpen = true");

    public async Task ShouldNotHaveReloadedAsync() =>
        await Expect(device.Page.Locator("html")).ToHaveJSPropertyAsync("keptOpen", true);

    private ILocator ItemOf(string foodId) =>
        Page.Locator($"[data-shopping-item][data-food-id='{foodId}']");
}
