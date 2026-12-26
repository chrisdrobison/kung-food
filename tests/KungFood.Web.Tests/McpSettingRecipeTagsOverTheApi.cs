using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool that changes only a recipe's tags, with nothing behind it (EdgeOnlySite). What it does to a recipe is tested on Postgres, in
/// KungFood.Integration.Tests/Recipes; which tokens are offered it, in McpSavingARecipeOverTheApi.
/// </summary>
public class McpSettingRecipeTagsOverTheApi
{
    private static readonly Guid Stew = Guid.NewGuid();

    [Test]
    public async Task The_tool_is_not_read_only_not_destructive_idempotent_and_closed_world_and_says_the_list_replaces_the_tags()
    {
        using var site = new McpSite();

        var listed = await site.ListToolsAsync(
            site.IssueToken(AccessTokenPermissions.ChangeRecipes)
        );

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "set_recipe_tags");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("description").GetString()!).Contains("whole list");
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
    }

    [Test]
    public async Task The_tags_are_sent_for_the_tokens_household_and_the_answer_gives_them_with_the_ones_before()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
        site.Answer<SetRecipeTags>(
            Result.Ok(new RecipeTagsSet(Stew, "Lentil stew", 3, ["dinner", "quick"], ["Soup"]))
        );

        var set = await site.CallAsync(
            token,
            "set_recipe_tags",
            new { id = Stew, tags = new[] { "dinner", "quick" } }
        );

        var sent = site.FindSent<SetRecipeTags>().Single();
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(sent.Caller.AccountId).IsEqualTo(site.Account);
        await Assert.That(sent.RecipeId).IsEqualTo(Stew);
        await Assert.That(string.Join("|", sent.Tags)).IsEqualTo("dinner|quick");
        await Assert.That(set.IsToolError).IsFalse().Because(set.Body);
        await Assert.That(set.Structured.GetProperty("id").GetGuid()).IsEqualTo(Stew);
        await Assert.That(set.Structured.GetProperty("version").GetInt32()).IsEqualTo(3);
        await Assert
            .That(set.Structured.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!))
            .IsEquivalentTo(["dinner", "quick"]);
        await Assert
            .That(set.Structured.GetProperty("before").EnumerateArray().Select(t => t.GetString()!))
            .IsEquivalentTo(["Soup"]);
        await Assert.That(set.Text).Contains("\"Lentil stew\"").And.Contains("dinner, quick");
        await Assert.That(set.Text).Contains("Before: Soup");
    }

    [Test]
    public async Task Each_refusal_is_a_tool_error_that_says_nothing_was_changed()
    {
        (IError Refusal, string Expected)[] refusals =
        [
            (new NoSuchRecipe(), "no recipe with that id"),
            (new RecipeVersionConflict(), "Try again"),
            (
                new RecipeTagInvalid("tags[0]", TagProblem.HasComma),
                "tags[0] is not a valid tag (HasComma)"
            ),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);
            site.Answer<SetRecipeTags>(Result.Fail<RecipeTagsSet>(refusal));

            var answer = await site.CallAsync(
                token,
                "set_recipe_tags",
                new { id = Stew, tags = new[] { "quick" } }
            );

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text).Contains(expected);
            await Assert.That(answer.Text).Contains("Nothing was changed");
        }
    }

    [Test]
    public async Task An_id_that_is_not_an_id_and_tags_that_are_null_are_tool_errors_that_send_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeRecipes);

        var badId = await site.CallAsync(
            token,
            "set_recipe_tags",
            new { id = "chili", tags = new[] { "quick" } }
        );
        var noTags = await site.CallAsync(
            token,
            "set_recipe_tags",
            new { id = Stew, tags = (string[]?)null }
        );

        await Assert.That(badId.IsToolError).IsTrue();
        await Assert.That(badId.Text).Contains("id must be a recipe id");
        await Assert.That(noTags.IsToolError).IsTrue();
        await Assert.That(noTags.Text).Contains("tags is required");
        await Assert.That(site.FindSent<SetRecipeTags>()).IsEmpty();
    }

    [Test]
    public async Task A_token_without_the_permission_is_refused_and_nothing_is_sent()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeShoppingList);

        var answer = await site.CallAsync(
            token,
            "set_recipe_tags",
            new { id = Stew, tags = new[] { "quick" } }
        );

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<SetRecipeTags>()).IsEmpty();
    }
}
