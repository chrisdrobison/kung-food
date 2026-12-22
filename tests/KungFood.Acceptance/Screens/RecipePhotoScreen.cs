using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipePhotoScreen(Device device)
{
    private static readonly LocatorAssertionsToBeVisibleOptions Slow = new() { Timeout = 90_000 };

    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Area => Main.GetByRole(AriaRole.Region, new() { Name = "Photo" });

    public Task ChoosePhotoAsync(string name) =>
        Area.GetByLabel("Add a photo")
            .SetInputFilesAsync(
                new FilePayload
                {
                    Name = name,
                    MimeType = "image/jpeg",
                    Buffer = File.ReadAllBytes(
                        Path.Combine(
                            AppContext.BaseDirectory,
                            "fixtures",
                            "images",
                            "orientation-1.jpg"
                        )
                    ),
                }
            );

    public Task ChooseSidewaysAsync(string name) =>
        Area.GetByLabel("Add a photo")
            .SetInputFilesAsync(
                new FilePayload
                {
                    Name = name,
                    MimeType = "image/jpeg",
                    Buffer = File.ReadAllBytes(
                        Path.Combine(
                            AppContext.BaseDirectory,
                            "fixtures",
                            "images",
                            "orientation-6.jpg"
                        )
                    ),
                }
            );

    public async Task RotateLeftAndUseAsync()
    {
        await Area.GetByRole(AriaRole.Button, new() { Name = "Crop and rotate" }).ClickAsync();
        var sheet = device.Page.GetByRole(AriaRole.Dialog, new() { Name = "Crop and rotate" });
        await Expect(sheet.GetByRole(AriaRole.Button, new() { Name = "Top left corner" }))
            .ToBeVisibleAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Rotate left" }).ClickAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Use photo" }).ClickAsync();
        await Expect(sheet).ToHaveCountAsync(0);
    }

    public async Task ShouldReportASizeAsync(string title, int width, int height)
    {
        await Expect(Area.GetByText("Preparing the photo"))
            .ToHaveCountAsync(0, new() { Timeout = 90_000 });
        var photo = Main.GetByRole(AriaRole.Img, new() { Name = $"Photo of {title}" });
        await Expect(photo).ToBeVisibleAsync(Slow);
        await Expect(photo).ToHaveAttributeAsync("width", width.ToString());
        await Expect(photo).ToHaveAttributeAsync("height", height.ToString());
    }

    public async Task ShouldShowItsPhotoAsync()
    {
        await Expect(Area.GetByText("Preparing the photo"))
            .ToHaveCountAsync(0, new() { Timeout = 90_000 });
        await Expect(Main.GetByRole(AriaRole.Img, new() { Name = "Photo of Lentil soup" }))
            .ToBeVisibleAsync(Slow);
    }

    public async Task ShouldShowItsPhotoFromOurStorageAsync(string title)
    {
        await Expect(Area.GetByText("Preparing the photo"))
            .ToHaveCountAsync(0, new() { Timeout = 90_000 });
        await Expect(Main.GetByRole(AriaRole.Img, new() { Name = $"Photo of {title}" }))
            .ToBeVisibleAsync(Slow);
        await Expect(Main.GetByRole(AriaRole.Img, new() { Name = $"Photo of {title}" }))
            .ToHaveAttributeAsync("src", new Regex(@"^/api/households/.+/photo/"));
    }

    public async Task ShouldHaveNoPhotoAsync(string title) =>
        await Expect(Main.GetByRole(AriaRole.Img, new() { Name = $"Photo of {title}" }))
            .ToHaveCountAsync(0);

    public async Task ShouldShowAThumbnailInTheListAsync(string title) =>
        await Expect(
                Main.GetByRole(AriaRole.Listitem)
                    .Filter(new() { HasText = title })
                    .Locator("[data-recipe-thumbnail]")
            )
            .ToBeVisibleAsync(Slow);

    public async Task ShouldSayItIsNotSavedYetAsync() =>
        await Expect(Area.GetByText("New photo, saved when you save the recipe"))
            .ToBeVisibleAsync();

    public async Task MarkForRemovalAsync()
    {
        await Area.GetByRole(AriaRole.Button, new() { Name = "Remove photo" }).ClickAsync();
        await Expect(Area.GetByText("The photo will be removed when you save the recipe"))
            .ToBeVisibleAsync();
    }

    public async Task SaveAndWaitForTheRecipeAsync()
    {
        await Main.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await device.Page.WaitForURLAsync(new Regex(@"/recipes/[^/]+$"));
    }

    public async Task LeaveWithoutSavingAsync()
    {
        void Accept(object? sender, IDialog dialog) => _ = dialog.AcceptAsync();
        device.Page.Dialog += Accept;
        try
        {
            await Main.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
            await device.Page.WaitForURLAsync(new Regex(@"/recipes/[^/]+$"));
        }
        finally
        {
            device.Page.Dialog -= Accept;
        }
    }

    public async Task ShouldHaveNoneAndNoWayToAddOneAsync(string title)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Img, new() { Name = $"Photo of {title}" }))
            .ToHaveCountAsync(0);
        await Expect(Main.GetByLabel("Add a photo")).ToHaveCountAsync(0);
    }
}
