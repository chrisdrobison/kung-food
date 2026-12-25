using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeCommentsScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Comments => Main.Locator("[data-recipe-comments]");

    private ILocator Panel => device.Page.GetByRole(AriaRole.Dialog);

    private ILocator PanelButton => Main.Locator("[data-shared-comments-open]");

    /// <summary>
    /// Waits for the recipe's comments and answers where they are: a side panel on another household's recipe, which it opens,
    /// else the page.
    /// </summary>
    private async Task<ILocator> OpenCommentsAsync()
    {
        await Expect(PanelButton.Or(Comments).First).ToBeVisibleAsync();
        if (!await PanelButton.IsVisibleAsync())
            return Comments;
        if (!await Panel.IsVisibleAsync())
            await PanelButton.ClickAsync();
        return Panel;
    }

    public async Task CommentAsync(string text)
    {
        var comments = await OpenCommentsAsync();
        var field = comments.GetByLabel("Add a comment");
        await field.FillAsync(text);
        await comments
            .GetByRole(AriaRole.Button, new() { Name = "Send", Exact = true })
            .ClickAsync();
        await Expect(field).ToHaveValueAsync("");
    }

    public async Task ReloadAsync()
    {
        await device.Page.ReloadAsync();
        await OpenCommentsAsync();
    }

    public async Task ShouldShowAsync(string text, string writer, string household)
    {
        var comments = await OpenCommentsAsync();
        var comment = comments.Locator("[data-recipe-comment]").Filter(new() { HasText = text });
        await Expect(comment).ToHaveCountAsync(1);
        await Expect(comment.Locator("[data-recipe-comment-writer]")).ToHaveTextAsync(writer);
        await Expect(comment.Locator("[data-recipe-comment-when]")).ToContainTextAsync(household);
    }
}
