using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class TagsScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Field =>
        Main.GetByRole(AriaRole.Combobox, new() { Name = "Add a tag", Exact = true });

    private ILocator Chips => Main.Locator("[data-tag-chip]");

    private readonly FilterSheet _filter = new(device);

    private ILocator FindTagToggle(string tag) =>
        _filter.Sheet.GetByRole(
            AriaRole.Button,
            new() { NameRegex = new Regex($"^{Regex.Escape(tag)} \\(\\d+\\)$") }
        );

    public async Task AddAsync(string tag)
    {
        var before = await Chips.CountAsync();
        await Field.FillAsync(tag);
        await Field.PressAsync("Enter");
        await Expect(Chips).ToHaveCountAsync(before + 1);
        await Expect(Field).ToHaveValueAsync("");
    }

    public async Task AddFromSuggestionsAsync(string typed, string tag)
    {
        var before = await Chips.CountAsync();
        await Field.FillAsync(typed);
        await Main.GetByRole(AriaRole.Option, new() { Name = tag, Exact = true }).ClickAsync();
        await Expect(Chips).ToHaveCountAsync(before + 1);
        await Expect(Chips.Last).ToContainTextAsync(tag);
    }

    public async Task ShouldShowOnTheRecipeAsync(string first, string second)
    {
        var tags = Main.GetByRole(AriaRole.Navigation, new() { Name = "Tags", Exact = true });
        await Expect(tags.GetByRole(AriaRole.Link)).ToHaveCountAsync(2);
        await Expect(tags.GetByRole(AriaRole.Link, new() { Name = first, Exact = true }))
            .ToBeVisibleAsync();
        await Expect(tags.GetByRole(AriaRole.Link, new() { Name = second, Exact = true }))
            .ToBeVisibleAsync();
    }

    public async Task FollowAsync(string tag)
    {
        await Main.GetByRole(AriaRole.Navigation, new() { Name = "Tags", Exact = true })
            .GetByRole(AriaRole.Link, new() { Name = tag, Exact = true })
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex($"/recipes\\?tag={Regex.Escape(tag)}"));
    }

    public async Task ToggleAsync(string tag, bool pressed)
    {
        await _filter.OpenAsync();
        await FindTagToggle(tag).ClickAsync();
        await Expect(FindTagToggle(tag))
            .ToHaveAttributeAsync("aria-pressed", pressed ? "true" : "false");
        await _filter.CloseAsync();
    }

    public async Task ShouldListAsync(IReadOnlyList<string> titles, string? status)
    {
        await Expect(Main.Locator("[data-recipe-list] > li")).ToHaveCountAsync(titles.Count);
        foreach (var title in titles)
            await Expect(Main.GetByRole(AriaRole.Link, new() { Name = title })).ToBeVisibleAsync();
        if (status is not null)
            await Expect(Main.Locator("[data-search-status]")).ToHaveTextAsync(status);
    }

    public async Task RenameAsync(string from, string to)
    {
        await _filter.OpenAsync();
        var sheet = _filter.Sheet;
        await sheet
            .GetByRole(AriaRole.Button, new() { Name = "Edit tags", Exact = true })
            .ClickAsync();
        await sheet.GetByLabel("Tag", new() { Exact = true }).SelectOptionAsync(from);
        await sheet.GetByLabel("New name", new() { Exact = true }).FillAsync(to);
        await sheet
            .GetByRole(AriaRole.Button, new() { Name = "Rename", Exact = true })
            .ClickAsync();
        await Expect(sheet.Locator("[data-tag-rename-notice]"))
            .ToContainTextAsync($"Renamed {from} to");
        await _filter.CloseAsync();
    }

    public async Task ShouldOfferAsync(IReadOnlyList<string> labelsWithCounts)
    {
        await _filter.OpenAsync();
        var toggles = _filter.Sheet.Locator("[data-tag-toggle]");
        await Expect(toggles).ToHaveCountAsync(labelsWithCounts.Count);
        for (var i = 0; i < labelsWithCounts.Count; i++)
            await Expect(toggles.Nth(i)).ToHaveAttributeAsync("aria-label", labelsWithCounts[i]);
        await _filter.CloseAsync();
    }
}
