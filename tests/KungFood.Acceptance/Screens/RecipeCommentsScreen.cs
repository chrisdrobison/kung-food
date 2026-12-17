using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeCommentsScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Comments => Main.Locator("[data-recipe-comments]");

    public async Task CommentAsync(string text)
    {
        var field = Comments.GetByLabel("Add a comment");
        await field.FillAsync(text);
        await Comments
            .GetByRole(AriaRole.Button, new() { Name = "Comment", Exact = true })
            .ClickAsync();
        await Expect(field).ToHaveValueAsync("");
    }

    public async Task ReloadAsync()
    {
        await device.Page.ReloadAsync();
        await Expect(Main.Locator("[data-recipe-comments]").First).ToBeVisibleAsync();
    }

    public async Task ShouldShowAsync(string text, string writer, string household)
    {
        var comment = Comments.Locator("[data-recipe-comment]").Filter(new() { HasText = text });
        await Expect(comment).ToHaveCountAsync(1);
        await Expect(comment.Locator("[data-recipe-comment-writer]")).ToHaveTextAsync(writer);
        await Expect(comment.Locator("[data-recipe-comment-when]")).ToContainTextAsync(household);
    }
}
