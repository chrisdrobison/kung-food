using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class PantryScreen(Device device)
{
    private double _firstLocationTop;

    private ILocator Page => device.Page.Locator("[data-pantry-page]");

    public async Task OpenAsync()
    {
        await device
            .Page.GetByRole(AriaRole.Link, new() { Name = "Pantry", Exact = true })
            .Locator("visible=true")
            .ClickAsync();
        await Expect(device.Page).ToHaveURLAsync(new Regex("/pantry$"));
        await Expect(Page).ToBeVisibleAsync();
    }

    public async Task AddLocationAsync(string name)
    {
        var form = Page;
        var field = Page.GetByLabel("New location");
        await Expect(
                field.Or(Page.GetByRole(AriaRole.Button, new() { Name = "More for the pantry" }))
            )
            .ToBeVisibleAsync();
        if (!await field.IsVisibleAsync())
        {
            await MoreMenu.ChooseAsync(device, Page, "More for the pantry", "Add a location");
            form = device.Page.GetByRole(AriaRole.Dialog);
        }
        await form.GetByLabel("New location").FillAsync(name);
        await device.Page.RunAndWaitForResponseAsync(
            () => form.Locator("[data-pantry-add-location]").ClickAsync(),
            response => response.Url.EndsWith("/pantry/locations", StringComparison.Ordinal)
        );
        await Expect(FindLocation(name)).ToBeVisibleAsync();
    }

    public async Task AddFoodAsync(string location, string search)
    {
        await ChooseAddPlaceAsync(location);
        await AddField.FillAsync(search);
        await Expect(FirstResult).ToBeVisibleAsync();
        await SaveFromAddBoxAsync(location, () => FirstResult.ClickAsync());
    }

    /// <summary>Types words in the add box and presses Enter, which adds them as typed.</summary>
    public async Task EnterInAddBoxAsync(string location, string words)
    {
        await ChooseAddPlaceAsync(location);
        await AddField.FillAsync(words);
        await SaveFromAddBoxAsync(location, () => AddField.PressAsync("Enter"));
    }

    private async Task ChooseAddPlaceAsync(string location)
    {
        var place = Page.GetByRole(AriaRole.Group, new() { Name = "Add to" })
            .GetByRole(AriaRole.Button, new() { Name = location, Exact = true });
        if (await place.CountAsync() > 0)
            await place.ClickAsync();
    }

    private async Task SaveFromAddBoxAsync(string location, Func<Task> save)
    {
        await device.Page.RunAndWaitForResponseAsync(save, response =>
            response.Url.EndsWith("/stock", StringComparison.Ordinal)
        );
        // On a phone the add box fills the screen, and says it there.
        var done = Page.Locator("[data-pantry-add-done]");
        if (await done.CountAsync() == 0)
        {
            await Toasts.ShouldSayAsync(device, $"to {location}.");
            return;
        }
        await Expect(Page.Locator("[data-pantry-add-said]")).ToContainTextAsync($"to {location}.");
        await done.ClickAsync();
    }

    /// <summary>Types a search in the add box, noting where the first location was before.</summary>
    public async Task SearchInAddBoxAsync(string search)
    {
        _firstLocationTop = await MeasureFirstLocationTopAsync();
        await AddField.FillAsync(search);
        await Expect(FirstResult).ToBeVisibleAsync();
    }

    public async Task FirstLocationShouldNotHaveMovedAsync()
    {
        await Expect(FirstResult).ToBeVisibleAsync();
        var top = await MeasureFirstLocationTopAsync();
        if (Math.Abs(top - _firstLocationTop) > 0.5)
            throw new Exception(
                $"The first location moved from {_firstLocationTop} to {top} px under the results"
            );
    }

    private async Task<double> MeasureFirstLocationTopAsync() =>
        (await Page.Locator("[data-pantry-location]").First.BoundingBoxAsync())!.Y;

    private ILocator AddField => Page.GetByRole(AriaRole.Combobox, new() { Name = "Add an item" });

    private ILocator FirstResult => Page.Locator("[data-pantry-food-result]").First;

    public async Task SetStateAsync(string foodId, string state)
    {
        await FindRow(foodId).Locator("[data-pantry-state]").ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () =>
                device
                    .Page.GetByRole(AriaRole.Menuitemcheckbox, new() { Name = state, Exact = true })
                    .ClickAsync(),
            response => response.Url.EndsWith("/state", StringComparison.Ordinal)
        );
    }

    public async Task MoveAsync(string foodId, string location)
    {
        await FindRow(foodId).Locator("[data-pantry-menu]").ClickAsync();
        await device.Page.RunAndWaitForResponseAsync(
            () =>
                device
                    .Page.GetByRole(
                        AriaRole.Menuitem,
                        new() { Name = $"Move to {location}", Exact = true }
                    )
                    .ClickAsync(),
            response => response.Url.EndsWith("/location", StringComparison.Ordinal)
        );
    }

    public async Task LocationsShouldSitSideBySideAsync()
    {
        var boxes = await ReadLocationBoxesAsync();
        for (var i = 1; i < boxes.Count; i++)
        {
            if (Math.Abs(boxes[i].Y - boxes[0].Y) > 2 || boxes[i].X < boxes[i - 1].X + 100)
                throw new Exception($"Location {i + 1} is not beside location {i}");
        }
    }

    public async Task LocationsShouldSitOneUnderTheOtherAsync()
    {
        var boxes = await ReadLocationBoxesAsync();
        for (var i = 1; i < boxes.Count; i++)
        {
            if (Math.Abs(boxes[i].X - boxes[0].X) > 2 || boxes[i].Y < boxes[i - 1].Y + 20)
                throw new Exception($"Location {i + 1} is not under location {i}");
        }
    }

    public async Task RowShouldBeAtMostAsync(string foodId, int height) =>
        AssertWithin(await MeasureHeightAsync(FindRow(foodId)), max: height);

    public async Task RowShouldBeAtLeastAsync(string foodId, int height) =>
        AssertWithin(await MeasureHeightAsync(FindRow(foodId)), min: height);

    private async Task<IReadOnlyList<(double X, double Y)>> ReadLocationBoxesAsync()
    {
        var locations = Page.Locator("[data-pantry-location]");
        await Expect(locations).ToHaveCountAsync(3);
        var boxes = new List<(double X, double Y)>();
        foreach (var section in await locations.AllAsync())
        {
            var box = (await section.BoundingBoxAsync())!;
            boxes.Add((box.X, box.Y));
        }
        return boxes;
    }

    private static async Task<double> MeasureHeightAsync(ILocator row) =>
        (await row.BoundingBoxAsync())!.Height;

    private static void AssertWithin(double height, int? min = null, int? max = null)
    {
        if (height < (min ?? 0) || height > (max ?? double.MaxValue))
            throw new Exception($"Expected a height of {min}..{max} px but it is {height} px");
    }

    private ILocator FindRow(string foodId) =>
        Page.Locator($"[data-pantry-stock][data-food-id='{foodId}']");

    public async Task ShouldShowAsync(string location, string foodId, string state) =>
        await Expect(
                FindLocation(location)
                    .Locator($"[data-pantry-stock][data-food-id='{foodId}'][data-state='{state}']")
            )
            .ToBeVisibleAsync();

    public async Task ShouldShowOwnItemAsync(string location, string name, string state) =>
        await Expect(
                FindLocation(location)
                    .Locator($"[data-pantry-stock][data-own-item][data-state='{state}']")
                    .Filter(new() { HasText = name })
            )
            .ToBeVisibleAsync();

    private ILocator FindLocation(string name) =>
        Page.Locator("[data-pantry-location]")
            .Filter(new() { Has = device.Page.GetByRole(AriaRole.Heading, new() { Name = name }) });
}
