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
        await OpenTheLinesOfTheRecipeAsync();
        await Dialog.Locator("[data-add-to-shopping-confirm]").ClickAsync();
        await Expect(device.Page.Locator("[data-add-to-shopping-done]")).ToBeVisibleAsync();
        await device.Page.Keyboard.PressAsync("Escape");
        await Expect(Dialog).ToBeHiddenAsync();
    }

    /// <summary>Presses Shop, or on a phone chooses Add to shopping in the recipe's menu.</summary>
    private async Task OpenTheLinesOfTheRecipeAsync()
    {
        var more = Main.GetByRole(
            AriaRole.Button,
            new() { Name = "More for this recipe", Exact = true }
        );
        await Expect(more).ToBeVisibleAsync();
        var shop = Main.Locator("[data-add-to-shopping]");
        if (await shop.CountAsync() > 0)
            await shop.ClickAsync();
        else
            await MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Add to shopping");
    }

    public async Task OpenAsync()
    {
        await device
            // The side bar's name also says how many items are left to buy.
            .Page.GetByRole(
                AriaRole.Link,
                new() { NameRegex = new Regex("^Shopping(, \\d+ to buy)?$") }
            )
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
        var item = FindItem(foodId);
        await Expect(item.Locator("[data-shopping-amount]")).ToHaveTextAsync(amount);
        await Expect(item.Locator("[data-shopping-recipes]")).ToContainTextAsync(firstRecipe);
        await Expect(item.Locator("[data-shopping-recipes]")).ToContainTextAsync(secondRecipe);
    }

    public async Task ShouldHaveOnlyAsync(string foodId)
    {
        await Expect(FindItem(foodId)).ToBeVisibleAsync();
        await Expect(Page.Locator("[data-shopping-item]")).ToHaveCountAsync(1);
    }

    public async Task TickAsync(string foodId)
    {
        var box = FindBox(foodId);
        await device.Page.RunAndWaitForResponseAsync(
            () => box.ClickAsync(),
            response => response.Url.EndsWith("/checked", StringComparison.Ordinal)
        );
        await ShouldBeTickedAsync(foodId);
    }

    public async Task PutTheCartAwayAsync()
    {
        await Page.Locator("[data-shopping-put-away]").ClickAsync();
        var confirm = Dialog.Locator("[data-pantry-put-confirm]");
        await Expect(confirm).ToBeVisibleAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () => confirm.ClickAsync(),
            response =>
                response.Url.EndsWith("/shopping-list/checked", StringComparison.Ordinal)
                && response.Request.Method == "DELETE"
        );
        await Toasts.ShouldSayAsync(device, "in the pantry.");
    }

    public async Task ChangeAmountAsync(string foodId, string amount)
    {
        await FindItem(foodId).Locator("[data-shopping-menu]").ClickAsync();
        var field = Dialog.GetByLabel("How much");
        await field.FillAsync(amount);
        await device.Page.RunAndWaitForResponseAsync(
            () => field.PressAsync("Enter"),
            response => response.Url.EndsWith("/amount", StringComparison.Ordinal)
        );
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Done", Exact = true }).ClickAsync();
        await Expect(Dialog).ToBeHiddenAsync();
    }

    public async Task ShouldShowAmountAsync(string foodId, string amount) =>
        await Expect(FindItem(foodId).Locator("[data-shopping-amount]")).ToHaveTextAsync(amount);

    /// <summary>Taps the row by screen position, as a finger does.</summary>
    public async Task TapAsync(string foodId, string part)
    {
        var item = FindItem(foodId);
        var box = FindBox(foodId);
        var checkedNow = await box.IsCheckedAsync();
        var area = part == "amount" ? item.Locator("[data-shopping-amount]") : item;
        var at = (await area.BoundingBoxAsync())!;
        var x = part == "amount" ? at.X + at.Width / 2 : at.X + at.Width - 70;
        var y = part == "amount" ? at.Y + at.Height / 2 : at.Y + 4;
        await device.Page.RunAndWaitForResponseAsync(
            () => device.Page.Touchscreen.TapAsync((float)x, (float)y),
            response => response.Url.EndsWith("/checked", StringComparison.Ordinal)
        );
        if (checkedNow)
            await ShouldBeUncheckedAsync(foodId);
        else
            await ShouldBeTickedAsync(foodId);
    }

    public async Task ShouldBeUncheckedAsync(string foodId) =>
        await Expect(FindBox(foodId)).Not.ToBeCheckedAsync();

    public async Task RowShouldBeAtMostAsync(string foodId, int height) =>
        AssertWithin(await MeasureHeightAsync(FindItem(foodId)), max: height);

    public async Task RowShouldBeAtLeastAsync(string foodId, int height) =>
        AssertWithin(await MeasureHeightAsync(FindItem(foodId)), min: height);

    /// <summary>A ticked thing is in the cart, which is opened to see it.</summary>
    public async Task ShouldBeTickedAsync(string foodId)
    {
        var cart = Page.Locator("[data-shopping-cart-toggle]");
        await Expect(cart).ToBeVisibleAsync();
        if (await cart.GetAttributeAsync("aria-expanded") != "true")
            await cart.ClickAsync();
        await Expect(FindBox(foodId)).ToBeCheckedAsync();
    }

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
        await FindBox(foodId).ClickAsync();
        await ShouldBeTickedAsync(foodId);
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

    /// <summary>Marks the document so a later reload can be detected.</summary>
    public async Task MarkThePageAsync() =>
        await device.Page.EvaluateAsync("document.documentElement.keptOpen = true");

    public async Task ShouldNotHaveReloadedAsync() =>
        await Expect(device.Page.Locator("html")).ToHaveJSPropertyAsync("keptOpen", true);

    private static async Task<double> MeasureHeightAsync(ILocator row) =>
        (await row.BoundingBoxAsync())!.Height;

    private static void AssertWithin(double height, int? min = null, int? max = null)
    {
        if (height < (min ?? 0) || height > (max ?? double.MaxValue))
            throw new Exception($"Expected a height of {min}..{max} px but it is {height} px");
    }

    private ILocator FindBox(string foodId) =>
        FindItem(foodId).Locator("[data-shopping-check] [role=checkbox]");

    private ILocator FindItem(string foodId) =>
        Page.Locator($"[data-shopping-item][data-food-id='{foodId}']");
}
