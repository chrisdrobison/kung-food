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

    public async Task TypeIngredientAsync(int group, int line, string text)
    {
        var box = FindTextbox(FindIngredientGroup(group), $"Ingredient {line}");
        await box.ClickAsync();
        await box.PressSequentiallyAsync(text);
    }

    public Task ReplaceIngredientAsync(int group, int line, string text) =>
        FindTextbox(FindIngredientGroup(group), $"Ingredient {line}").FillAsync(text);

    public async Task ShouldShowPartsAsync(string quantity, string unit, string food, string note)
    {
        var group = FindIngredientGroup(1);
        var menu = group.GetByRole(
            AriaRole.Button,
            new() { Name = "More for Ingredient 1 of ingredient group 1", Exact = true }
        );
        await menu.ClickAsync();
        var show = device.Page.GetByRole(AriaRole.Menuitem, new() { Name = "Show the parts" });
        if (await show.CountAsync() > 0)
            await show.ClickAsync();
        else
            await device.Page.Keyboard.PressAsync("Escape");
        await Expect(FindTextbox(group, "Quantity")).ToHaveValueAsync(quantity);
        await Expect(group.GetByRole(AriaRole.Combobox, new() { Name = "Unit", Exact = true }))
            .ToHaveValueAsync(unit);
        await Expect(FindTextbox(group, "Food")).ToHaveValueAsync(food);
        await Expect(FindTextbox(group, "Note")).ToHaveValueAsync(note);
    }

    public async Task AddIngredientGroupAsync(string name)
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Add a group to ingredients" })
            .ClickAsync();
        await FindTextbox(FindIngredientGroup(2), "Name of ingredient group 2").FillAsync(name);
    }

    private ILocator FindStepField(int step) =>
        Main.GetByRole(AriaRole.Combobox, new() { Name = $"Step {step}", Exact = true });

    public Task TypeStepAsync(int step, string text) => FindStepField(step).FillAsync(text);

    public async Task TypeStepKeyByKeyAsync(int step, string text)
    {
        await FindStepField(step).ClickAsync();
        await FindStepField(step).PressSequentiallyAsync(text);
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

    public Task RemoveIngredientLineAsync(int group, int line) =>
        MoreMenu.ChooseAsync(
            device,
            FindIngredientGroup(group),
            $"More for Ingredient {line} of ingredient group {group}",
            "Remove"
        );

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
        Expect(FindTextbox(FindIngredientGroup(2), "Name of ingredient group 2"))
            .ToHaveValueAsync(name);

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
        var box = FindTextbox(FindIngredientGroup(group), $"Ingredient {line}");
        await box.ClickAsync();
        await box.EvaluateAsync(
            "(box, text) => { const data = new DataTransfer(); data.setData('text/plain', text); box.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true })); }",
            text
        );
    }

    private ILocator Undo => Main.GetByRole(AriaRole.Button, new() { Name = "Undo", Exact = true });

    public Task ShouldSayAsync(string notice) =>
        Expect(
                Main.GetByRole(AriaRole.Status)
                    .Filter(
                        new()
                        {
                            Has = device.Page.GetByRole(
                                AriaRole.Button,
                                new() { Name = "Undo", Exact = true }
                            ),
                            HasText = notice,
                        }
                    )
            )
            .ToBeVisibleAsync();

    public Task UndoPasteAsync() => Undo.ClickAsync();

    public Task ShouldHaveIngredientGroupsAsync(int count) =>
        Expect(
                Main.GetByRole(
                    AriaRole.Group,
                    new() { NameRegex = new Regex(@"^ingredient group \d+$") }
                )
            )
            .ToHaveCountAsync(count);

    public Task ShouldShowGroupNameAsync(int group, string name) =>
        Expect(FindTextbox(FindIngredientGroup(group), $"Name of ingredient group {group}"))
            .ToHaveValueAsync(name);

    public Task ShouldShowLineTextAsync(int group, int line, string text) =>
        Expect(FindTextbox(FindIngredientGroup(group), $"Ingredient {line}"))
            .ToHaveValueAsync(text);

    public Task ShouldHaveFocusOnMoveHandleAsync(int group, int line) =>
        Expect(FindMoveHandle(group, line)).ToBeFocusedAsync();

    public Task ShouldAnnounceAsync(string announcement) =>
        Expect(device.Page.GetByRole(AriaRole.Status)).ToHaveTextAsync(announcement);

    public Task RemoveIngredientGroupAsync(int group) =>
        MoreMenu.ChooseAsync(
            device,
            FindIngredientGroup(group),
            $"More for ingredient group {group}",
            "Remove group, keep its lines"
        );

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
        var handle = FindMoveHandle(fromGroup, line);
        await handle.ScrollIntoViewIfNeededAsync();
        var target = FindTextbox(FindIngredientGroup(toGroup), "Ingredient 1");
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
