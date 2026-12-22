using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class SuggestingTagsFromAPage
{
    private static ImportDraft CreateDraft(
        string[]? keywords = null,
        string[]? categories = null,
        string[]? cuisines = null,
        string title = "Lentil Stew"
    ) =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = title,
                Ingredients = ["1 cup lentils"],
                StepSections = [new(null, ["Cook."])],
                Keywords = keywords ?? [],
                Categories = categories ?? [],
                Cuisines = cuisines ?? [],
                Method = ExtractionSource.JsonLd,
            }
        )!;

    private static string JoinSuggestedTags(ImportDraft draft) =>
        string.Join("|", draft.SuggestedTags);

    [Test]
    public async Task Keywords_then_category_then_cuisine_are_offered_in_that_order()
    {
        var draft = CreateDraft(["weeknight", "one pot"], ["Dinner"], ["Indian"]);

        await Assert.That(JoinSuggestedTags(draft)).IsEqualTo("weeknight|one pot|Dinner|Indian");
    }

    [Test]
    public async Task A_value_with_commas_is_split_and_each_label_trimmed()
    {
        var draft = CreateDraft(["weeknight,  one   pot ,"], ["Dinner, Main"]);

        await Assert.That(JoinSuggestedTags(draft)).IsEqualTo("weeknight|one pot|Dinner|Main");
    }

    [Test]
    public async Task A_label_repeated_by_case_or_accents_is_offered_once_with_its_first_spelling()
    {
        var draft = CreateDraft(["Vegetarian", "crème"], ["vegetarian"], ["CREME"]);

        await Assert.That(JoinSuggestedTags(draft)).IsEqualTo("Vegetarian|crème");
    }

    [Test]
    public async Task A_label_over_forty_characters_or_empty_is_dropped_and_forty_is_kept()
    {
        var forty = new string('k', 40);
        var draft = CreateDraft([new string('k', 41), "", "  ", forty, "ok"]);

        await Assert.That(JoinSuggestedTags(draft)).IsEqualTo($"{forty}|ok");
    }

    [Test]
    public async Task At_most_ten_are_offered_the_first_ten()
    {
        var draft = CreateDraft([.. Enumerable.Range(1, 12).Select(i => $"tag{i}")]);

        await Assert.That(draft.SuggestedTags.Count).IsEqualTo(10);
        await Assert.That(draft.SuggestedTags[9]).IsEqualTo("tag10");
    }

    [Test]
    [Arguments("Easy Creamy Ramen (Tantanmen-Style)", "Easy Creamy Ramen (Tantanmen-Style)")]
    [Arguments("Easy Creamy Ramen (Tantanmen-Style)", "creamy ramen tantanmen style recipe")]
    [Arguments("Crème Brûlée", "The Best Creme Brulee Recipes")]
    public async Task A_label_that_only_repeats_the_title_is_not_offered(string title, string label)
    {
        var draft = CreateDraft([label, "Chef Joshua Weissman recipe"], title: title);

        await Assert.That(JoinSuggestedTags(draft)).IsEqualTo("Chef Joshua Weissman recipe");
    }

    [Test]
    [Arguments("Easy Creamy Ramen", "ramen")]
    [Arguments("Easy Brownies", "brownies")]
    public async Task A_label_that_names_the_kind_of_dish_in_the_title_is_offered(
        string title,
        string label
    )
    {
        await Assert.That(JoinSuggestedTags(CreateDraft([label], title: title))).IsEqualTo(label);
    }

    [Test]
    public async Task A_page_with_none_offers_none()
    {
        await Assert.That(CreateDraft().SuggestedTags).IsEmpty();
    }
}
