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

    public Task AddAsync(string name) =>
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
                    .GetByRole(AriaRole.Presentation)
            )
            .ToBeVisibleAsync(Slow);

    public async Task RemoveAfterConfirmingAsync()
    {
        await Area.GetByRole(AriaRole.Button, new() { Name = "Remove photo" }).ClickAsync();
        await device
            .Page.GetByRole(AriaRole.Dialog)
            .GetByRole(AriaRole.Button, new() { Name = "Remove photo" })
            .ClickAsync();
        await Expect(Area.GetByLabel("Add a photo")).ToBeVisibleAsync();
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
