using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipesScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    public async Task OpenListAsync()
    {
        await device.Page.GotoAsync("/recipes");
        await Expect(Main.GetByText("Loading recipes")).ToHaveCountAsync(0);
    }

    public async Task ShouldListAsync(int count, string title) =>
        await Expect(
                Main.Locator("[data-recipe-title]")
                    .Filter(new() { HasTextRegex = new Regex($"^{Regex.Escape(title)}$") })
            )
            .ToHaveCountAsync(count);

    public Task OpenRecipeAsync(string title) =>
        Main.GetByRole(AriaRole.Link, new() { Name = title }).ClickAsync();

    public async Task ShouldShowAsync(string ingredient, string step)
    {
        await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = ingredient }))
            .ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = step }))
            .ToBeVisibleAsync();
    }

    public Task SetWindowAsync(int width, int height) =>
        device.Page.SetViewportSizeAsync(width, height);

    public async Task ScrollToTheLastStepAsync()
    {
        var last = Main.Locator("[data-panel='method'] li").Last;
        await last.ScrollIntoViewIfNeededAsync();
        await Expect(last).ToBeInViewportAsync();
    }

    public async Task IngredientShouldBeInTheWindowAsync(string ingredient, bool aboveTheTabBar)
    {
        var line = Main.Locator("[data-ingredient]").Filter(new() { HasText = ingredient }).First;
        await Expect(line).ToBeVisibleAsync();
        await Expect(line).ToBeInViewportAsync(new() { Ratio = 1 });
        if (!aboveTheTabBar)
            return;
        var clear = await line.EvaluateAsync<bool>(
            "(el) => el.getBoundingClientRect().bottom <= document.querySelector('[data-shell=\"phone\"] nav').getBoundingClientRect().top"
        );
        await Assert.That(clear).IsTrue();
    }

    public async Task ShouldWarnAsync(string warning) =>
        await Expect(Main.Locator("[data-recipe-conflict]").Filter(new() { HasText = warning }))
            .ToHaveCountAsync(1);

    public async Task ShouldBeEmptyWithAWayToAddAsync()
    {
        await Expect(Main).ToContainTextAsync("Add your first recipe");
        await Expect(Main.GetByRole(AriaRole.Link, new() { Name = "Write it" })).ToBeVisibleAsync();
    }
}
