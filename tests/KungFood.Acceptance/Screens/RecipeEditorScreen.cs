using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeEditorScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator FindIngredientGroup(int number) =>
        Main.GetByRole(AriaRole.Group, new() { Name = $"ingredient group {number}", Exact = true });

    private ILocator FindTextbox(ILocator scope, string name) =>
        scope.GetByRole(AriaRole.Textbox, new() { Name = name, Exact = true });

    private ILocator Title => Main.GetByRole(AriaRole.Textbox, new() { Name = "Title" });

    public async Task StartNewAsync(string title)
    {
        await AddMenu.ChooseAsync(device, "Write it");
        await Expect(Title).ToBeVisibleAsync();
        if (title.Length > 0)
            await Title.FillAsync(title);
    }

    private ILocator FindLine(int group, int line) =>
        FindIngredientGroup(group).Locator("li[data-item]").Nth(line - 1);

    private ILocator FindIngredientField(int group, int line) =>
        FindTextbox(FindIngredientGroup(group), $"Ingredient {line}");

    private async Task<ILocator> OpenIngredientAsync(int group, int line)
    {
        var box = FindIngredientField(group, line);
        var row = FindLine(group, line).Locator("[data-row]");
        await Expect(box.Or(row)).ToBeVisibleAsync();
        if (await box.CountAsync() == 0)
            await row.ClickAsync();
        return box;
    }

    public async Task TypeIngredientAsync(int group, int line, string text)
    {
        var box = await OpenIngredientAsync(group, line);
        await box.ClickAsync();
        await box.PressSequentiallyAsync(text);
    }

    public async Task ReplaceIngredientAsync(int group, int line, string text) =>
        await (await OpenIngredientAsync(group, line)).FillAsync(text);

    public async Task ShouldShowPartsAsync(string quantity, string unit, string food, string note)
    {
        var group = FindIngredientGroup(1);
        await group.GetByRole(AriaRole.Button, new() { Name = "Change the parts" }).ClickAsync();
        await Expect(FindTextbox(group, "Quantity")).ToHaveValueAsync(quantity);
        await Expect(group.GetByRole(AriaRole.Combobox, new() { Name = "Unit", Exact = true }))
            .ToHaveValueAsync(unit);
        await Expect(FindTextbox(group, "Food")).ToHaveValueAsync(food);
        await Expect(FindTextbox(group, "Note")).ToHaveValueAsync(note);
    }

    public async Task AddIngredientGroupAsync(string name)
    {
        await Main.GetByRole(
                AriaRole.Button,
                new() { Name = "Add a heading to ingredients", Exact = true }
            )
            .ClickAsync();
        var box = FindTextbox(FindIngredientGroup(2), "Name of ingredient group 2");
        await box.FillAsync(name);
        await box.PressAsync("Enter");
    }

    private ILocator FindStepField(int step) =>
        Main.GetByRole(AriaRole.Combobox, new() { Name = $"Step {step}", Exact = true });

    private async Task<ILocator> OpenStepAsync(int step)
    {
        var box = FindStepField(step);
        if (await box.CountAsync() > 0)
            return box;
        var items = Main.Locator("[data-editor-list='step'] li[data-item]");
        if (await items.CountAsync() >= step)
            await items.Nth(step - 1).Locator("[data-row]").ClickAsync();
        else
            await Main.GetByRole(AriaRole.Button, new() { Name = "Add a step", Exact = true })
                .ClickAsync();
        return box;
    }

    public async Task TypeStepAsync(int step, string text) =>
        await (await OpenStepAsync(step)).FillAsync(text);

    public async Task TypeStepKeyByKeyAsync(int step, string text)
    {
        var box = await OpenStepAsync(step);
        await box.ClickAsync();
        await box.PressSequentiallyAsync(text);
    }

    public Task PickIngredientByClickAsync(string name) =>
        Main.GetByRole(AriaRole.Option, new() { Name = name }).ClickAsync();

    public async Task PickFirstIngredientByKeyboardAsync()
    {
        await Expect(Main.GetByRole(AriaRole.Listbox)).ToBeVisibleAsync();
        await device.Page.Keyboard.PressAsync("Enter");
    }

    public async Task ShouldReadStepWithLinkAsync(int step, string text, string linked)
    {
        await Expect(FindStepField(step)).ToHaveValueAsync(text);
        await Expect(
                Main.GetByRole(
                    AriaRole.List,
                    new() { Name = $"Ingredients linked in step {step}", Exact = true }
                )
            )
            .ToContainTextAsync(linked);
    }

    public async Task RemoveIngredientLineAsync(int group, int line)
    {
        await OpenIngredientAsync(group, line);
        await FindLine(group, line)
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Remove ") })
            .ClickAsync();
    }

    public async Task ShouldShowMarkedIngredientAsync(string step, string marked, string line)
    {
        await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = step }))
            .ToBeVisibleAsync();
        var mark = Main.Locator("[data-step-link]");
        await Expect(mark).ToHaveTextAsync(marked);
        await Expect(mark).ToHaveAccessibleDescriptionAsync($"Ingredient: {line}");
    }

    public async Task ShouldShowStepWithNoMarkedIngredientAsync(string step)
    {
        await Expect(Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = step }))
            .ToBeVisibleAsync();
        await Expect(Main.Locator("[data-step-link]")).ToHaveCountAsync(0);
    }

    public Task SaveAsync() =>
        Main.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();

    public async Task OpenEditorAsync()
    {
        await MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Edit");
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Edit recipe" }))
            .ToBeVisibleAsync();
    }

    public Task ShouldShowIngredientGroupNamedAsync(string name) =>
        ShouldShowGroupNameAsync(2, name);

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

    private ILocator FindMoveHandle(int group, int line) =>
        FindIngredientGroup(group)
            .GetByRole(
                AriaRole.Button,
                new() { Name = $"Move Ingredient {line} of ingredient group {group}." }
            );

    public Task FocusMoveHandleAsync(int group, int line) =>
        FindMoveHandle(group, line).FocusAsync();

    public Task PressAltDownAsync() => device.Page.Keyboard.PressAsync("Alt+ArrowDown");

    public async Task PasteIntoIngredientAsync(int group, int line, string text)
    {
        var box = await OpenIngredientAsync(group, line);
        await box.ClickAsync();
        await box.EvaluateAsync(
            "(box, text) => { const data = new DataTransfer(); data.setData('text/plain', text); box.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true })); }",
            text
        );
    }

    private ILocator Announcement => Main.Locator("[data-editor-announcement]");

    public Task ShouldSayAsync(string notice) => Expect(Announcement).ToHaveTextAsync(notice);

    public Task UndoPasteAsync() =>
        Main.GetByRole(AriaRole.Button, new() { Name = "Undo", Exact = true }).ClickAsync();

    public Task ShouldHaveIngredientGroupsAsync(int count) =>
        Expect(
                Main.GetByRole(
                    AriaRole.Group,
                    new() { NameRegex = new Regex(@"^ingredient group \d+$") }
                )
            )
            .ToHaveCountAsync(count);

    public Task ShouldShowGroupNameAsync(int group, string name) =>
        Expect(
                FindIngredientGroup(group)
                    .GetByRole(
                        AriaRole.Button,
                        new() { Name = $"Edit heading {name}", Exact = true }
                    )
            )
            .ToBeVisibleAsync();

    public async Task ShouldShowLineTextAsync(int group, int line, string text)
    {
        var box = FindIngredientField(group, line);
        var row = FindLine(group, line).Locator("[data-row]");
        await Expect(box.Or(row)).ToBeVisibleAsync();
        if (await box.CountAsync() > 0)
            await Expect(box).ToHaveValueAsync(text);
        else
            await Expect(row).ToHaveAttributeAsync("aria-label", $"Edit {text}");
    }

    public Task ShouldHaveFocusOnMoveHandleAsync(int group, int line) =>
        Expect(FindMoveHandle(group, line)).ToBeFocusedAsync();

    public Task ShouldAnnounceAsync(string announcement) =>
        Expect(Announcement).ToHaveTextAsync(announcement);

    public async Task RemoveIngredientGroupAsync(int group)
    {
        var section = FindIngredientGroup(group);
        await section
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Edit heading ") })
            .ClickAsync();
        await section
            .GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Remove heading ") })
            .ClickAsync();
    }

    public async Task ShouldShowIngredientInGroupAsync(string ingredient, string group)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Pancakes", Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(
                Main.GetByRole(AriaRole.Group, new() { Name = group, Exact = true })
                    .GetByRole(AriaRole.Listitem)
                    .Filter(new() { HasText = ingredient })
            )
            .ToBeVisibleAsync();
    }

    public async Task DragLineByTouchAsync(int fromGroup, int line, int toGroup)
    {
        await OpenIngredientAsync(fromGroup, line);
        var handle = FindMoveHandle(fromGroup, line);
        await handle.ScrollIntoViewIfNeededAsync();
        var target = FindLine(toGroup, 1);
        var far = (await FindCenterAsync(target)).Y - 500;
        if (far > 0)
        {
            await device.Page.Mouse.WheelAsync(0, (float)far);
            await device.Page.WaitForTimeoutAsync(300);
        }
        var from = await FindCenterAsync(handle);
        var to = await FindCenterAsync(target);
        var cdp = await device.Page.Context.NewCDPSessionAsync(device.Page);
        await cdp.SendAsync("Input.dispatchTouchEvent", BuildTouchEvent("touchStart", from));
        const int steps = 12;
        for (var i = 1; i <= steps; i++)
        {
            await cdp.SendAsync(
                "Input.dispatchTouchEvent",
                BuildTouchEvent(
                    "touchMove",
                    (from.X + (to.X - from.X) * i / steps, from.Y + (to.Y - from.Y) * i / steps)
                )
            );
            await device.Page.WaitForTimeoutAsync(30);
        }
        await cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchEnd",
                ["touchPoints"] = Array.Empty<object>(),
            }
        );
        await Expect(Announcement).ToContainTextAsync("moved to position");
    }

    private static Dictionary<string, object> BuildTouchEvent(
        string type,
        (double X, double Y) at
    ) =>
        new()
        {
            ["type"] = type,
            ["touchPoints"] = new[]
            {
                new Dictionary<string, object> { ["x"] = at.X, ["y"] = at.Y },
            },
        };

    private static async Task<(double X, double Y)> FindCenterAsync(ILocator locator)
    {
        var box = await locator.BoundingBoxAsync()
            ?? throw new InvalidOperationException("The element is not on screen.");
        return (box.X + box.Width / 2, box.Y + box.Height / 2);
    }
}
