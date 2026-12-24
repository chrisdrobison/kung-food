using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class CookbooksScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Dialog => device.Page.GetByRole(AriaRole.Dialog);

    private ILocator Rows => Main.Locator("[data-cookbook-recipe]");

    private ILocator Saved => Main.Locator("[data-cookbook-saved]");

    public async Task OpenListAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })
            .GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Cookbooks(, \\d+ new)?$") })
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/cookbooks$"));
        await Expect(Main.GetByText("Loading cookbooks")).ToHaveCountAsync(0);
    }

    public async Task CreateAsync(string name)
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "New cookbook" }).ClickAsync();
        await Dialog.GetByRole(AriaRole.Textbox, new() { Name = "Name" }).FillAsync(name);
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(Main.Locator("[data-cookbook-name]")).ToContainTextAsync(name);
    }

    public async Task ShouldBeEmptyAsync()
    {
        await Expect(Main.Locator("[data-cookbook-name]")).ToBeVisibleAsync();
        await Expect(Rows).ToHaveCountAsync(0);
    }

    public async Task PutTheOpenRecipeInAsync(string cookbook)
    {
        await MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Cookbooks");
        var tick = Dialog.GetByRole(AriaRole.Checkbox, new() { Name = cookbook, Exact = true });
        await tick.ClickAsync();
        await Expect(tick).ToBeCheckedAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    public async Task FollowFromTheRecipeAsync(string cookbook)
    {
        await Main.GetByRole(AriaRole.Link, new() { Name = cookbook, Exact = true }).ClickAsync();
        await Expect(Main.Locator("[data-cookbook-name]")).ToContainTextAsync(cookbook);
    }

    public async Task AddRecipeAsync(string title)
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Add recipes" }).ClickAsync();
        await Dialog
            .GetByRole(AriaRole.Button, new() { Name = $"Add {title}", Exact = true })
            .First.ClickAsync();
        await Expect(Dialog.Locator("[data-add-status]")).ToContainTextAsync($"{title} added");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Done" }).ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    public async Task MoveUpAsync(string title)
    {
        await MoreMenu.ChooseAsync(device, Main, "More for this cookbook", "Change order");
        var handle = Main.GetByRole(
            AriaRole.Button,
            new() { NameRegex = new Regex($"^Move {Regex.Escape(title)}, position") }
        );
        await handle.FocusAsync();
        await handle.PressAsync("Alt+ArrowUp");
        await Expect(Saved).ToHaveTextAsync("Saved");
        await Main.GetByRole(AriaRole.Button, new() { Name = "Done", Exact = true }).ClickAsync();
    }

    public async Task RemoveAsync(string title)
    {
        await OpenTheRecipePanelAsync(title);
        await Dialog
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Take it out of ") })
            .ClickAsync();
        await Expect(Rows.Filter(new() { HasText = title })).ToHaveCountAsync(0);
    }

    public async Task FindDuplicatesAsync()
    {
        await MoreMenu.ChooseAsync(device, Main, "More for this cookbook", "Find duplicates");
        await Expect(Dialog.Locator("[data-duplicates-asking]")).ToHaveCountAsync(0);
    }

    public async Task ShouldSayInDuplicatesAsync(string words) =>
        await Expect(Dialog.GetByRole(AriaRole.Status).Filter(new() { HasText = words }))
            .ToBeVisibleAsync();

    public async Task RemoveFirstDuplicateAsync() =>
        await Dialog
            .GetByRole(
                AriaRole.Button,
                new() { NameRegex = new Regex("^Remove .* from cookbook$") }
            )
            .First.ClickAsync();

    public async Task FinishDuplicatesAsync()
    {
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Done", Exact = true }).ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    public async Task DeleteAsync()
    {
        await MoreMenu.ChooseAsync(device, Main, "More for this cookbook", "Delete cookbook");
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Delete cookbook" }).ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/cookbooks$"));
    }

    public async Task MakeSectionAsync(string name)
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "New section" }).ClickAsync();
        var field = Main.GetByRole(AriaRole.Textbox, new() { Name = "Section name" });
        await field.FillAsync(name);
        await field.PressAsync("Enter");
        await Expect(field).ToHaveCountAsync(0);
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = name, Level = 2 }))
            .ToBeVisibleAsync();
    }

    public async Task MoveToSectionAsync(string title, string section)
    {
        await OpenTheRecipePanelAsync(title);
        await Dialog.GetByRole(AriaRole.Radio, new() { Name = section, Exact = true }).ClickAsync();
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Done", Exact = true }).ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
        await Expect(FindSection(section).Locator("[data-cookbook-recipe]"))
            .ToContainTextAsync(title);
        // The move shows before it is saved, and a reload would cut the save off.
        await Expect(Saved).ToHaveTextAsync("Saved");
    }

    public async Task ShouldListInSectionAsync(string section, string title)
    {
        await Expect(FindSection(section).Locator("[data-cookbook-recipe]"))
            .ToContainTextAsync(title);
    }

    private async Task OpenTheRecipePanelAsync(string title) =>
        await Main.GetByRole(
                AriaRole.Button,
                new() { Name = $"Move or remove {title}", Exact = true }
            )
            .ClickAsync();

    private ILocator FindSection(string name) =>
        Main.Locator("[data-cookbook-section]")
            .Filter(
                new()
                {
                    Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = name, Level = 2 }),
                }
            );

    public async Task ReloadAsync() => await device.Page.ReloadAsync();

    public async Task ShouldListInOrderAsync(params string[] titles)
    {
        await Expect(Rows).ToHaveCountAsync(titles.Length);
        for (var at = 0; at < titles.Length; at++)
            await Expect(Rows.Nth(at)).ToContainTextAsync(titles[at]);
    }

    public async Task ShouldHaveNoCookbooksAsync()
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Cookbooks", Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(Main.Locator("[data-cookbook-row]")).ToHaveCountAsync(0);
    }
}
