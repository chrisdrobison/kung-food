using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Imports;

public class SuggestingTagsFromAPage
{
    private static ImportDraft Draft(
        string[]? keywords = null,
        string[]? categories = null,
        string[]? cuisines = null
    ) =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Lentil Stew",
                Ingredients = ["1 cup lentils"],
                StepSections = [new(null, ["Cook."])],
                Keywords = keywords ?? [],
                Categories = categories ?? [],
                Cuisines = cuisines ?? [],
                Method = ExtractedMethod.JsonLd,
            }
        )!;

    private static string Joined(ImportDraft draft) => string.Join("|", draft.SuggestedTags);

    [Test]
    public async Task Keywords_then_category_then_cuisine_are_offered_in_that_order()
    {
        var draft = Draft(["weeknight", "one pot"], ["Dinner"], ["Indian"]);

        await Assert.That(Joined(draft)).IsEqualTo("weeknight|one pot|Dinner|Indian");
    }

    [Test]
    public async Task A_value_with_commas_is_split_and_each_label_trimmed()
    {
        var draft = Draft(["weeknight,  one   pot ,"], ["Dinner, Main"]);

        await Assert.That(Joined(draft)).IsEqualTo("weeknight|one pot|Dinner|Main");
    }

    [Test]
    public async Task A_label_repeated_by_case_or_accents_is_offered_once_with_its_first_spelling()
    {
        var draft = Draft(["Vegetarian", "crème"], ["vegetarian"], ["CREME"]);

        await Assert.That(Joined(draft)).IsEqualTo("Vegetarian|crème");
    }

    [Test]
    public async Task A_label_over_forty_characters_or_empty_is_dropped_and_forty_is_kept()
    {
        var forty = new string('k', 40);
        var draft = Draft([new string('k', 41), "", "  ", forty, "ok"]);

        await Assert.That(Joined(draft)).IsEqualTo($"{forty}|ok");
    }

    [Test]
    public async Task At_most_ten_are_offered_the_first_ten()
    {
        var draft = Draft([.. Enumerable.Range(1, 12).Select(i => $"tag{i}")]);

        await Assert.That(draft.SuggestedTags.Count).IsEqualTo(10);
        await Assert.That(draft.SuggestedTags[9]).IsEqualTo("tag10");
    }

    [Test]
    public async Task A_page_with_none_offers_none()
    {
        await Assert.That(Draft().SuggestedTags).IsEmpty();
    }

    [Test]
    public async Task Saving_keeps_the_tags_the_member_left_and_nothing_else()
    {
        var system = await ImportsSystem.StartAsync();
        await using var _ = system;
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var page = ImportsSystem.PageOf("<html>Pancakes</html>");
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system
            .Fake<FakeRecipePageReader>()
            .Serve(
                page.FinalUrl,
                ImportsSystem.Pancakes() with
                {
                    Keywords = ["breakfast", "quick"],
                    Categories = ["Brunch"],
                }
            );
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var import = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);
        await Assert
            .That(string.Join("|", import.Draft!.SuggestedTags))
            .IsEqualTo("breakfast|quick|Brunch");

        var saved = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Pancakes",
                [],
                [],
                import.Id,
                Facts: new RecipeFactsDraft(Tags: ["breakfast", "Brunch", "my own"])
            )
        );

        await Assert.That(string.Join("|", saved.Value.Tags)).IsEqualTo("breakfast|Brunch|my own");
    }
}
