using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeHistoryScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Version(int number) =>
        Main.GetByRole(AriaRole.Listitem)
            .Filter(
                new()
                {
                    Has = device.Page.GetByRole(
                        AriaRole.Heading,
                        new() { NameRegex = new Regex($"^Version {number}\\b") }
                    ),
                }
            );

    public async Task OpenAsync()
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = "History", Exact = true }).ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Version 1" }))
            .ToBeVisibleAsync();
    }

    public async Task ShouldListVersionsAsync(IReadOnlyList<int> numbers, string savedBy)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Level = 2 }))
            .ToHaveCountAsync(numbers.Count);
        foreach (var number in numbers)
            await Expect(Version(number)).ToContainTextAsync($"Saved by {savedBy}");
    }

    public Task ShouldSayAsync(int number, string sentence) =>
        Expect(Version(number)).ToContainTextAsync(sentence);

    public async Task RestoreAsync(int number)
    {
        await Version(number)
            .GetByRole(AriaRole.Button, new() { Name = "Restore this version" })
            .ClickAsync();
        await Version(number)
            .GetByRole(AriaRole.Button, new() { Name = $"Restore version {number}", Exact = true })
            .ClickAsync();
    }

    public Task GoBackToTheRecipeAsync() =>
        Main.GetByRole(AriaRole.Link, new() { Name = "Back to recipe" }).ClickAsync();

    public Task ShouldShowAmountAsync(string amount, string food) =>
        Expect(
                Main.GetByRole(AriaRole.Listitem)
                    .Filter(new() { HasText = amount })
                    .Filter(new() { HasText = food })
            )
            .ToBeVisibleAsync();
}
