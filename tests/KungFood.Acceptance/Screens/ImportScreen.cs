using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ImportScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator SourcePanel => Main.GetByRole(AriaRole.Region, new() { Name = "The page" });

    private ILocator UnsureLine =>
        Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Not sure about this line" });

    public async Task StartAsync()
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = "Import from a web address" })
            .ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Import a recipe" }))
            .ToBeVisibleAsync();
    }

    public async Task ImportAsync(Uri address)
    {
        await Main.GetByRole(AriaRole.Textbox, new() { Name = "Recipe web address" })
            .FillAsync(address.AbsoluteUri);
        await Main.GetByRole(AriaRole.Button, new() { Name = "Import recipe" }).ClickAsync();
    }

    public async Task ShouldShowDraftAsync(string title, int ingredients, int steps)
    {
        await Expect(
                Main.GetByRole(AriaRole.Heading, new() { Name = "Review the imported recipe" })
            )
            .ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Textbox, new() { Name = "Title" }))
            .ToHaveValueAsync(title);
        await Expect(
                Main.GetByRole(
                    AriaRole.Textbox,
                    new() { NameRegex = new Regex(@"^Ingredient \d+$") }
                )
            )
            .ToHaveCountAsync(ingredients);
        await Expect(
                Main.GetByRole(AriaRole.Combobox, new() { NameRegex = new Regex(@"^Step \d+$") })
            )
            .ToHaveCountAsync(steps);
    }

    public async Task ShouldLinkToTheSourceBesideTheDraftAsync(Uri address)
    {
        var link = SourcePanel.GetByRole(AriaRole.Link, new() { Name = "Smoky Lentil" });
        await Expect(link).ToBeVisibleAsync();
        await Expect(link).ToHaveAttributeAsync("href", address.AbsoluteUri);
        await Expect(link).ToHaveAttributeAsync("target", "_blank");
        await Expect(link).ToHaveAttributeAsync("rel", "noopener noreferrer");
    }

    public async Task ShouldFlagTheLineAsync(string originalText)
    {
        await Expect(UnsureLine).ToHaveCountAsync(1);
        await Expect(UnsureLine).ToContainTextAsync($"As written on the page: {originalText}");
    }

    public async Task ShouldNotFlagAnyLineAsync() => await Expect(UnsureLine).ToHaveCountAsync(0);

    public async Task FillTheFlaggedLineAsync(string quantity, string food)
    {
        await UnsureLine
            .GetByRole(AriaRole.Textbox, new() { Name = "Quantity", Exact = true })
            .FillAsync(quantity);
        await UnsureLine
            .GetByRole(AriaRole.Textbox, new() { Name = "Food", Exact = true })
            .FillAsync(food);
    }

    public async Task ShouldShowRecipeImportedFromAsync(string title, Uri address)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        var link = Main.GetByRole(AriaRole.Link, new() { Name = $"{address.Authority} (opens" });
        await Expect(link).ToBeVisibleAsync();
        await Expect(link).ToHaveAttributeAsync("href", address.AbsoluteUri);
    }

    public Task LeaveWithoutSavingAsync() => device.Page.GotoAsync("/recipes");

    public async Task ShouldSayItDidNotWorkAsync(string reason) =>
        await Expect(Main).ToContainTextAsync(reason);

    public async Task ShouldSayTheImportDidNotWorkAsync() =>
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "This import did not work" }))
            .ToBeVisibleAsync();

    public async Task TryAgainAsync()
    {
        var before = device.Page.Url;
        await Main.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
        await Expect(device.Page).Not.ToHaveURLAsync(before);
    }
}
