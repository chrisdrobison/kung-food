using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class ImportScreen(Device device)
{
    private string? _importPage;

    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Dialog =>
        device.Page.GetByRole(AriaRole.Dialog, new() { Name = "Delete this recipe?" });

    private ILocator SourcePanel => Main.GetByRole(AriaRole.Region, new() { Name = "The page" });

    private ILocator UnsureLine =>
        Main.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Not sure about this line" });

    public async Task StartImportAsync()
    {
        await AddMenu.ChooseAsync(device, "Web address");
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Import a recipe" }))
            .ToBeVisibleAsync();
    }

    public Task ChoosePastedTextAsync() =>
        Main.GetByRole(AriaRole.Radio, new() { Name = "Pasted text" })
            .CheckAsync(new() { Force = true });

    public Task ChooseFileAsync() =>
        Main.GetByRole(AriaRole.Radio, new() { Name = "File" }).CheckAsync(new() { Force = true });

    public async Task ImportFileAsync(
        string name,
        byte[] content,
        string mimeType = "application/pdf"
    )
    {
        await Main.GetByLabel("Recipe file")
            .SetInputFilesAsync(
                new FilePayload
                {
                    Name = name,
                    MimeType = mimeType,
                    Buffer = content,
                }
            );
        await Main.GetByRole(AriaRole.Button, new() { Name = "Import file" }).ClickAsync();
    }

    private ILocator Queue => Main.Locator("[data-import-queue]");

    public async Task ShouldOfferAChoiceOfAsync(int count) =>
        await Expect(
                Main.GetByRole(
                    AriaRole.Heading,
                    new() { Name = $"This file holds {count} recipes" }
                )
            )
            .ToBeVisibleAsync();

    public async Task ChooseRecipesAsync(params string[] titles)
    {
        foreach (var title in titles)
            await Main.GetByRole(AriaRole.Checkbox, new() { Name = title }).CheckAsync();
        await Main.GetByRole(AriaRole.Button, new() { Name = "Import the selected recipes" })
            .ClickAsync();
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Already chosen" }))
            .ToBeVisibleAsync();
    }

    public async Task OpenTheImportScreenAsync()
    {
        await device.Page.GotoAsync("/recipes/import");
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Import a recipe" }))
            .ToBeVisibleAsync();
    }

    public async Task ShouldQueueUnderAsync(string document, params string[] titles)
    {
        await Expect(Queue.GetByRole(AriaRole.Heading, new() { Name = "Imports in progress" }))
            .ToBeVisibleAsync();
        await Expect(Queue.Locator("[data-import-item]").Filter(new() { HasText = document }).First)
            .ToContainTextAsync("Waiting for you to choose recipes");
        foreach (var title in titles)
            await Expect(
                    Queue
                        .Locator("[data-import-children] [data-import-item]")
                        .Filter(new() { HasText = title })
                )
                .ToContainTextAsync("Ready to review");
    }

    public Task OpenFromTheQueueAsync(string name) =>
        Queue.GetByRole(AriaRole.Link, new() { Name = name }).ClickAsync();

    public async Task ShouldSayScansAreReadByAiAsync() =>
        await Expect(Main).ToContainTextAsync("A scan or photo is sent to an AI model.");

    public async Task ShouldShowTheFileTextAsync(string fragment) =>
        await Expect(
                Main.GetByRole(AriaRole.Region, new() { Name = "The text taken from the file" })
            )
            .ToContainTextAsync(fragment);

    public async Task ShouldShowRecipeFromFileAsync(string title, string name)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(Main).Not.ToContainTextAsync($"Imported from the file {name}");
    }

    public async Task ImportTextAsync(string text)
    {
        await Main.GetByRole(AriaRole.Textbox, new() { Name = "Recipe text" }).FillAsync(text);
        await Main.GetByRole(AriaRole.Button, new() { Name = "Import recipe" }).ClickAsync();
    }

    public async Task ShouldShowThePastedTextAsync(string fragment) =>
        await Expect(Main.GetByRole(AriaRole.Region, new() { Name = "The text you pasted" }))
            .ToContainTextAsync(fragment);

    public async Task ShouldShowRecipeFromPastedTextAsync(string title)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        await Expect(Main).Not.ToContainTextAsync("Imported from pasted text");
    }

    public async Task ShouldExplainTheTextCouldNotBeSplitAsync() =>
        await Expect(Main).ToContainTextAsync("This text could not be split");

    public async Task ShouldHaveTitleAsync(string title) =>
        await Expect(Main.GetByRole(AriaRole.Textbox, new() { Name = "Title" }))
            .ToHaveValueAsync(title);

    public async Task ImportAsync(Uri address)
    {
        await Main.GetByRole(AriaRole.Textbox, new() { Name = "Recipe web address" })
            .FillAsync(address.AbsoluteUri);
        await Main.GetByRole(AriaRole.Button, new() { Name = "Import recipe" }).ClickAsync();
    }

    private ILocator PagePhoto => Main.Locator("[data-import-photo][data-photo-state=kept]");

    public async Task ShouldOfferTagsAsync(string first, string second)
    {
        var chips = Main.Locator("[data-tag-chip]");
        await Expect(chips).ToHaveCountAsync(2);
        await Expect(chips.Filter(new() { HasText = first })).ToHaveCountAsync(1);
        await Expect(chips.Filter(new() { HasText = second })).ToHaveCountAsync(1);
    }

    public async Task ShouldShowThePagePhotoTickedAsync(string label)
    {
        await Expect(PagePhoto.GetByRole(AriaRole.Img))
            .ToBeVisibleAsync(new() { Timeout = 90_000 });
        await Expect(PagePhoto.GetByRole(AriaRole.Img))
            .ToHaveAttributeAsync("src", new Regex(@"^/api/households/.+/imports/.+/image\?v="));
        await Expect(PagePhoto.GetByRole(AriaRole.Checkbox, new() { Name = label }))
            .ToBeCheckedAsync();
    }

    public Task UntickPhotoAsync(string label) =>
        PagePhoto.GetByRole(AriaRole.Checkbox, new() { Name = label }).UncheckAsync();

    public async Task ShouldShowDraftAsync(string title, int ingredients, int steps)
    {
        await Expect(
                Main.GetByRole(AriaRole.Heading, new() { Name = "Review the imported recipe" })
            )
            .ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Textbox, new() { Name = "Title" }))
            .ToHaveValueAsync(title);
        await Expect(
                Main.GetByRole(
                    AriaRole.Textbox,
                    new() { NameRegex = new Regex(@"^Ingredient \d+$") }
                )
            )
            .ToHaveCountAsync(ingredients);
        await Expect(
                Main.GetByRole(AriaRole.Combobox, new() { NameRegex = new Regex(@"^Step \d+$") })
            )
            .ToHaveCountAsync(steps);
        _importPage = device.Page.Url;
    }

    private ILocator DuplicateNotice => Main.Locator("[data-duplicate-notice]");

    public async Task ShouldWarnOfADuplicateAsync()
    {
        await Expect(DuplicateNotice)
            .ToContainTextAsync("You already have this recipe from the same page");
    }

    public async Task ShouldNotWarnOfADuplicateAsync() =>
        await Expect(Main.GetByText("You already have this recipe")).ToHaveCountAsync(0);

    public Task OpenTheExistingRecipeAsync(string title) =>
        DuplicateNotice.GetByRole(AriaRole.Link, new() { Name = title }).ClickAsync();

    public async Task ShouldLinkToTheSourceBesideTheDraftAsync(Uri address)
    {
        var link = SourcePanel.GetByRole(AriaRole.Link, new() { Name = "Smoky Lentil" });
        await Expect(link).ToBeVisibleAsync();
        await Expect(link).ToHaveAttributeAsync("href", address.AbsoluteUri);
        await Expect(link).ToHaveAttributeAsync("target", "_blank");
        await Expect(link).ToHaveAttributeAsync("rel", "noopener noreferrer");
    }

    public async Task ShouldFlagTheLineAsync(string originalText)
    {
        await Expect(UnsureLine).ToHaveCountAsync(1);
        await Expect(UnsureLine).ToContainTextAsync($"As written on the page: {originalText}");
    }

    public async Task ShouldNotFlagAnyLineAsync() => await Expect(UnsureLine).ToHaveCountAsync(0);

    public async Task FillTheFlaggedLineAsync(string quantity, string food)
    {
        await UnsureLine
            .GetByRole(AriaRole.Textbox, new() { Name = "Quantity", Exact = true })
            .FillAsync(quantity);
        await UnsureLine
            .GetByRole(AriaRole.Textbox, new() { Name = "Food", Exact = true })
            .FillAsync(food);
    }

    public async Task ShouldShowRecipeImportedFromAsync(string title, Uri address)
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 }))
            .ToBeVisibleAsync();
        var link = Main.GetByRole(AriaRole.Link, new() { Name = $"{address.Authority} (opens" });
        await Expect(link).ToBeVisibleAsync();
        await Expect(link).ToHaveAttributeAsync("href", address.AbsoluteUri);
    }

    public async Task ShouldPrefillTheFactsAsync(
        string amount,
        string unit,
        int prep,
        int cook,
        int total
    )
    {
        await Expect(Main.GetByLabel("Servings", new() { Exact = true })).ToHaveValueAsync(amount);
        await Expect(Main.GetByLabel("Unit (optional)")).ToHaveValueAsync(unit);
        await Expect(Main.GetByLabel("Prep, minutes")).ToHaveValueAsync($"{prep}");
        await Expect(Main.GetByLabel("Cook, minutes")).ToHaveValueAsync($"{cook}");
        await Expect(Main.GetByLabel("Total, minutes")).ToHaveValueAsync($"{total}");
    }

    public Task ShouldShowTheFactAsync(string fact, string text) =>
        Expect(Main.Locator($"[data-recipe-facts] [data-fact='{fact}'] dd")).ToHaveTextAsync(text);

    public async Task ShouldShowServingsAsync(int servings, string unit)
    {
        var stepper = Main.Locator("[data-servings]");
        await Expect(stepper.GetByRole(AriaRole.Spinbutton)).ToHaveValueAsync($"{servings}");
        await Expect(stepper).ToContainTextAsync(unit);
    }

    public Task ShouldShowTheAmountOfAsync(string food, string amount) =>
        Expect(
                Main.Locator("[data-ingredient]")
                    .Filter(new() { HasText = food })
                    .Locator("[data-amount]")
            )
            .ToHaveTextAsync(amount);

    public async Task SetTheServingsAsync(int servings)
    {
        var field = Main.GetByRole(AriaRole.Spinbutton, new() { Name = "Servings" });
        await field.FillAsync($"{servings}");
        await field.PressAsync("Tab");
    }

    public Task LeaveWithoutSavingAsync() => device.Page.GotoAsync("/recipes");

    public async Task ShouldSayItDidNotWorkAsync(string reason) =>
        await Expect(Main).ToContainTextAsync(reason);

    public async Task ShouldSayTheImportDidNotWorkAsync() =>
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "This import did not work" }))
            .ToBeVisibleAsync();

    public async Task TryAgainAsync()
    {
        var before = device.Page.Url;
        await Main.GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
        await Expect(device.Page).Not.ToHaveURLAsync(before);
    }

    public Task ChooseDeleteAsync() =>
        MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Delete");

    public async Task ShouldWarnAsync(string sentence) =>
        await Expect(Dialog).ToContainTextAsync(sentence);

    public Task ConfirmDeletingAsync() =>
        Dialog.GetByRole(AriaRole.Button, new() { Name = "Delete recipe" }).ClickAsync();

    public async Task CancelDeletingAsync()
    {
        await Dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    public async Task ShouldShowDeletedNoticeAsync()
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Recipes", Level = 1 }))
            .ToBeVisibleAsync();
        await Toasts.ShouldSayAsync(device, "was deleted.");
        await Expect(Main).ToContainTextAsync("Add your first recipe");
    }

    public Task ReopenAsync() => device.Page.GotoAsync(_importPage!);

    public async Task ShouldSayRecipeDeletedAsync()
    {
        await Expect(Main.GetByRole(AriaRole.Heading, new() { Name = "Recipe deleted" }))
            .ToBeVisibleAsync();
        await Expect(Main.GetByRole(AriaRole.Button, new() { Name = "Import again" }))
            .ToBeVisibleAsync();
    }
}
