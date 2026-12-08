using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeEditorScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator IngredientGroup(int number) =>
        Main.GetByRole(AriaRole.Group, new() { Name = $"ingredient group {number}", Exact = true });

    private ILocator Textbox(ILocator scope, string name) =>
        scope.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true });

    private ILocator Title => Main.GetByRole(AriaRole.Textbox, new() { Name = "Title" });

    public async Task StartNewAsync(string title)
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = "Add a recipe" }).ClickAsync();
        await Expect(Title).ToBeVisibleAsync();
        if (title.Length > 0)
            await Title.FillAsync(title);
    }

    public async Task TypeIngredientAsync(int group, int line, string text)
    {
        var box = Textbox(IngredientGroup(group), $"Ingredient {line}");
        await box.ClickAsync();
        await box.PressSequentiallyAsync(text);
    }

    public Task ReplaceIngredientAsync(int group, int line, string text) =>
        Textbox(IngredientGroup(group), $"Ingredient {line}").FillAsync(text);

    public async Task ShouldShowPartsAsync(string quantity, string unit, string food, string note)
    {
        var group = IngredientGroup(1);
        await Expect(Textbox(group, "Quantity")).ToHaveValueAsync(quantity);
        await Expect(group.GetByRole(AriaRole.Combobox, new() { Name = "Unit", Exact = true }))
            .ToHaveValueAsync(unit);
        await Expect(Textbox(group, "Food")).ToHaveValueAsync(food);
        await Expect(Textbox(group, "Note")).ToHaveValueAsync(note);
    }

    public async Task AddIngredientGroupAsync(string name)
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Add an ingredient group" })
            .ClickAsync();
        await Textbox(IngredientGroup(2), "Name of ingredient group 2").FillAsync(name);
    }

    public Task TypeStepAsync(int step, string text) =>
        Textbox(Main, $"Step {step}").FillAsync(text);

    public Task SaveAsync() =>
        Main.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();

    public async Task OpenEditorAsync()
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = "Edit", Exact = true }).ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Edit recipe" }))
            .ToBeVisibleAsync();
    }

    public Task ShouldShowIngredientGroupNamedAsync(string name) =>
        Expect(Textbox(IngredientGroup(2), "Name of ingredient group 2")).ToHaveValueAsync(name);

    public async Task ChangeTitleAsync(string title)
    {
        await Expect(Title).Not.ToHaveValueAsync("");
        await Title.FillAsync(title);
    }

    public async Task ShouldShowRecipeAsync(
        string title,
        string firstIngredient,
        string secondIngredient,
        string step
    )
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        foreach (var text in new[] { firstIngredient, secondIngredient, step })
            await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = text }))
                .ToBeVisibleAsync();
    }

    public async Task ShouldSayTheTitleIsMissingAsync()
    {
        await Expect(Main).ToContainTextAsync("Enter a title for the recipe.");
        await Expect(Title).ToBeFocusedAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/recipes/new$"));
    }
}
