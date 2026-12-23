using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeHistoryScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator FindVersionRow(int number) =>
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
        await MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Versions");
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Version 1" }))
            .ToBeVisibleAsync();
    }

    public async Task ShouldListVersionsAsync(IReadOnlyList<int> numbers, string savedBy)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Level = 2 }))
            .ToHaveCountAsync(numbers.Count);
        foreach (var number in numbers)
            await Expect(FindVersionRow(number)).ToContainTextAsync($"Saved by {savedBy}");
    }

    public Task ShouldSayAsync(int number, string sentence) =>
        Expect(FindVersionRow(number)).ToContainTextAsync(sentence);

    public async Task RestoreAsync(int number)
    {
        await MoreMenu.ChooseAsync(
            device,
            FindVersionRow(number),
            $"More for version {number}",
            "Restore this version"
        );
        await FindVersionRow(number)
            .GetByRole(AriaRole.Button, new() { Name = $"Restore version {number}", Exact = true })
            .ClickAsync();
    }

    public Task GoBackToTheRecipeAsync() => Main.Locator("[data-back-to-recipe]").ClickAsync();

    public Task ShouldShowAmountAsync(string amount, string food) =>
        Expect(
                Main.GetByRole(AriaRole.Listitem)
                    .Filter(new() { HasText = amount })
                    .Filter(new() { HasText = food })
            )
            .ToBeVisibleAsync();
}
