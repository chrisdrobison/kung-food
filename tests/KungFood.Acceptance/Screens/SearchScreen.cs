using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class SearchScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Field => Main.GetByRole(AriaRole.Searchbox, new() { Name = "Search recipes" });

    private ILocator Results => Main.GetByRole(AriaRole.Listitem);

    public Task SearchForAsync(string text) => Field.FillAsync(text);

    public Task FilterByCookbookAsync(string name) =>
        Main.GetByLabel("Filter by cookbook")
            .SelectOptionAsync(new SelectOptionValue { Label = name });

    public async Task ShouldListOnlyAsync(string title)
    {
        await Expect(Results).ToHaveCountAsync(1);
        await Expect(Results.First).ToContainTextAsync(title);
    }

    public async Task ShouldListBothAsync(string first, string second)
    {
        await Expect(Results).ToHaveCountAsync(2);
        await Expect(Main.GetByRole(AriaRole.Link, new() { Name = first })).ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Link, new() { Name = second })).ToBeVisibleAsync();
        await Expect(Field).ToHaveValueAsync("");
    }

    public Task ShouldSayWhereAsync(string title, string matchLine) =>
        Expect(Results.Filter(new() { HasText = title })).ToContainTextAsync(matchLine);

    public Task ShouldSayNothingMatchesAsync(string text) =>
        Expect(Main).ToContainTextAsync($"No recipes match \"{text}\".");

    public Task ClearWithTheFieldButtonAsync() =>
        Main.GetByRole(AriaRole.Button, new() { Name = "Clear the search box" }).ClickAsync();

    public Task ClearWithTheMessageButtonAsync() =>
        Main.GetByRole(AriaRole.Button, new() { Name = "Clear search", Exact = true }).ClickAsync();
}
