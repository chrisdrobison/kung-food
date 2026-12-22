using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Web.Tests;

/// <summary>
/// The cookbook read tools and search_recipes' cookbook argument, with nothing behind them: each answer a handler can give is stubbed at
/// the bus (EdgeOnlySite). Which recipes a cookbook holds, its order and the household it belongs to are the cookbook handlers' own tests;
/// which tokens are offered the tools is in McpOverTheApi.
/// </summary>
public class McpCookbooksOverTheApi
{
    private static CookbookListing CreateCookbookListing(
        string name,
        int count,
        string? description = null
    ) => new(Guid.NewGuid(), name, description, count);

    private static RecipeListing CreateRecipeListing(string title) =>
        new(Guid.NewGuid(), title, McpRecipeFixtures.Day);

    [Test]
    public async Task Listing_cookbooks_asks_for_the_callers_household_and_gives_each_cookbook_with_its_id_name_and_recipe_count()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var weeknights = CreateCookbookListing("Weeknights", 3, "Quick dinners");
        var baking = CreateCookbookListing("Baking", 0);
        site.Answer<ListCookbooks>((IReadOnlyList<CookbookListing>)[baking, weeknights]);

        var answer = await site.CallAsync(token, "list_cookbooks");

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert
            .That(site.FindSent<ListCookbooks>().Single().Caller.HouseholdId)
            .IsEqualTo(site.Household);
        await Assert.That(answer.Structured.GetProperty("count").GetInt32()).IsEqualTo(2);
        var second = answer.Structured.GetProperty("cookbooks")[1];
        await Assert.That(second.GetProperty("id").GetGuid()).IsEqualTo(weeknights.Id);
        await Assert.That(second.GetProperty("name").GetString()).IsEqualTo("Weeknights");
        await Assert.That(second.GetProperty("description").GetString()).IsEqualTo("Quick dinners");
        await Assert.That(second.GetProperty("recipeCount").GetInt32()).IsEqualTo(3);
        await Assert
            .That(answer.Text)
            .Contains("Weeknights")
            .And.Contains(weeknights.Id.ToString());
    }

    [Test]
    public async Task Getting_a_cookbook_gives_its_recipes_with_id_and_title_in_the_order_the_app_returned_them()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var cookbook = CreateCookbookListing("Weeknights", 2);
        var second = CreateRecipeListing("Zucchini soup");
        var first = CreateRecipeListing("Apple pie");
        site.Answer<GetCookbook>(
            Result.Ok(
                new CookbookContents(
                    new Cookbook(
                        cookbook.Id,
                        "Weeknights",
                        null,
                        McpRecipeFixtures.Day,
                        McpRecipeFixtures.Day,
                        [second.Id, first.Id]
                    ),
                    [second, first]
                )
            )
        );

        var answer = await site.CallAsync(token, "get_cookbook", new { id = cookbook.Id });

        var sent = site.FindSent<GetCookbook>().Single();
        await Assert.That(sent.CookbookId).IsEqualTo(cookbook.Id);
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert
            .That(answer.Structured.GetProperty("name").GetString())
            .IsEqualTo("Weeknights");
        var recipes = answer.Structured.GetProperty("recipes").EnumerateArray().ToList();
        await Assert
            .That(recipes.Select(r => r.GetProperty("title").GetString()!))
            .IsEquivalentTo(["Zucchini soup", "Apple pie"], CollectionOrdering.Matching);
        await Assert.That(recipes[0].GetProperty("id").GetGuid()).IsEqualTo(second.Id);
        await Assert.That(answer.Text).Contains("get_recipe");
    }

    [Test]
    public async Task A_cookbook_with_sections_prints_each_non_empty_section_s_name_above_its_recipes_with_numbering_running_on()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var (loose, soup, bread) = (
            CreateRecipeListing("Rice"),
            CreateRecipeListing("Lentil soup"),
            CreateRecipeListing("Rye")
        );
        site.Answer<GetCookbook>(
            Result.Ok(
                new CookbookContents(
                    new Cookbook(
                        Guid.NewGuid(),
                        "Weeknights",
                        null,
                        McpRecipeFixtures.Day,
                        McpRecipeFixtures.Day,
                        [loose.Id],
                        [
                            new CookbookSection(Guid.NewGuid(), "Soups", [soup.Id]),
                            new CookbookSection(Guid.NewGuid(), "Empty", []),
                            new CookbookSection(Guid.NewGuid(), "Bakes", [bread.Id]),
                        ]
                    ),
                    [loose, soup, bread]
                )
            )
        );

        var answer = await site.CallAsync(token, "get_cookbook", new { id = Guid.NewGuid() });

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var lines = answer.Text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        await Assert.That(lines[1]).StartsWith("1. Rice");
        await Assert.That(lines[2]).IsEqualTo("Soups");
        await Assert.That(lines[3]).StartsWith("2. Lentil soup");
        await Assert.That(lines[4]).IsEqualTo("Bakes");
        await Assert.That(lines[5]).StartsWith("3. Rye");
        await Assert.That(answer.Text).DoesNotContain("Empty");
        var recipes = answer.Structured.GetProperty("recipes").EnumerateArray().ToList();
        await Assert.That(recipes[0].TryGetProperty("section", out _)).IsFalse();
        await Assert.That(recipes[1].GetProperty("section").GetString()).IsEqualTo("Soups");
        await Assert.That(recipes[2].GetProperty("section").GetString()).IsEqualTo("Bakes");
    }

    [Test]
    public async Task A_cookbook_the_household_does_not_have_and_an_id_that_is_not_one_are_tool_errors_that_point_to_list_cookbooks()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<GetCookbook>(Result.Fail<CookbookContents>(new NoSuchCookbook()));

        var unknown = await site.CallAsync(token, "get_cookbook", new { id = Guid.NewGuid() });
        var garbled = await site.CallAsync(token, "get_cookbook", new { id = "nope" });

        await Assert.That(unknown.IsToolError).IsTrue();
        await Assert
            .That(unknown.Text)
            .Contains("no cookbook with that id")
            .And.Contains("list_cookbooks");
        await Assert.That(garbled.IsToolError).IsTrue();
        await Assert.That(garbled.Text).Contains("list_cookbooks");
        await Assert.That(site.FindSent<GetCookbook>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Search_passes_the_cookbook_on_and_an_unknown_one_or_a_garbled_id_is_a_tool_error()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var cookbook = Guid.NewGuid();
        site.Answer<ListRecipes>(
            asked => asked.CookbookId == cookbook,
            Result.Ok((IReadOnlyList<RecipeListing>)[CreateRecipeListing("Apple pie")])
        );
        site.Answer<ListRecipes>(
            asked => asked.CookbookId != cookbook,
            Result.Fail<IReadOnlyList<RecipeListing>>(new NoSuchCookbook())
        );

        var found = await site.CallAsync(token, "search_recipes", new { cookbookId = cookbook });
        var unknown = await site.CallAsync(
            token,
            "search_recipes",
            new { cookbookId = Guid.NewGuid() }
        );
        var garbled = await site.CallAsync(token, "search_recipes", new { cookbookId = "nope" });

        await Assert.That(found.Structured.GetProperty("count").GetInt32()).IsEqualTo(1);
        await Assert.That(unknown.IsToolError).IsTrue();
        await Assert.That(unknown.Text).Contains("list_cookbooks");
        await Assert.That(garbled.IsToolError).IsTrue();
        await Assert.That(site.FindSent<ListRecipes>().Count).IsEqualTo(2);
    }
}
