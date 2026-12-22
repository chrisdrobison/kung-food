using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Cookbooks;

public class SuggestingTags
{
    private static readonly DateTimeOffset At = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static RecipeListing CreateRecipe(int number, params string[] tags) =>
        new(Guid.NewGuid(), $"Recipe {number}", At, Tags: tags);

    // Recipes 1 to 20, none with a tag, unless a test lists its own.
    private static readonly RecipeListing[] Plain =
    [
        .. Enumerable.Range(1, 20).Select(n => CreateRecipe(n)),
    ];

    private static SuggestedTagAnswer CreateTagAnswer(string label, params int[] numbers) =>
        new(label, numbers);

    private static IReadOnlyList<SuggestedTag> Read(
        IReadOnlyList<RecipeListing> listed,
        RecipeTagCount[] household,
        params SuggestedTagAnswer[] answer
    ) => TagSuggestionReading.Read(listed, household, new TagSuggestionAnswer(answer));

    private static IReadOnlyList<SuggestedTag> Read(params SuggestedTagAnswer[] answer) =>
        Read(Plain, [], answer);

    private static Guid[] GetIds(IReadOnlyList<RecipeListing> listed, params int[] numbers) =>
        [.. numbers.Select(n => listed[n - 1].Id)];

    private static Guid[] GetRecipeIds(SuggestedTag tag) => [.. tag.Recipes.Select(r => r.Id)];

    [Test]
    public async Task A_number_not_in_the_list_is_dropped_and_a_number_repeated_in_one_tag_counts_once()
    {
        var read = Read(
            CreateTagAnswer("Soup", 0, 1, 1, 2, 21, -3),
            CreateTagAnswer("Salad", 2, 3)
        );

        await Assert.That(read.Select(t => t.Label)).IsEquivalentTo(["Soup", "Salad"]);
        await Assert.That(GetRecipeIds(read[0])).IsEquivalentTo(GetIds(Plain, 1, 2));
        await Assert.That(GetRecipeIds(read[1])).IsEquivalentTo(GetIds(Plain, 2, 3));
    }

    [Test]
    public async Task A_recipe_is_given_with_its_title_so_the_page_can_show_it()
    {
        var read = Read(CreateTagAnswer("Soup", 2, 1));

        await Assert
            .That(read[0].Recipes.Select(r => r.Title))
            .IsEquivalentTo(["Recipe 1", "Recipe 2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_label_is_cleaned_as_a_tags_is_and_one_that_fails_a_tags_rules_is_dropped()
    {
        var read = Read(
            CreateTagAnswer("  Main   Dishes ", 1, 2),
            CreateTagAnswer("   ", 1, 2),
            CreateTagAnswer(new string('a', 41), 1, 2),
            CreateTagAnswer("quick, easy", 1, 2),
            CreateTagAnswer("bell\u0007", 1, 2),
            CreateTagAnswer(new string('a', 40), 3, 4)
        );

        await Assert
            .That(read.Select(t => t.Label))
            .IsEquivalentTo(["Main Dishes", new string('a', 40)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Two_answers_with_one_key_are_one_tag_in_the_first_spelling_with_both_sets_of_recipes()
    {
        var read = Read(CreateTagAnswer("Café", 1), CreateTagAnswer("CAFE ", 2, 3));

        await Assert.That(read.Count).IsEqualTo(1);
        await Assert.That(read[0].Label).IsEqualTo("Café");
        await Assert.That(GetRecipeIds(read[0])).IsEquivalentTo(GetIds(Plain, 1, 2, 3));
    }

    [Test]
    public async Task A_key_the_household_has_means_that_tag_in_the_households_spelling_and_it_is_not_new()
    {
        var read = Read(
            Plain,
            [new("Weeknight", 9), new("Soup", 4)],
            CreateTagAnswer("weeknight", 1),
            CreateTagAnswer("Stew", 2, 3)
        );

        await Assert
            .That(read.Select(t => (t.Label, t.IsNew)))
            .IsEquivalentTo([("Weeknight", false), ("Stew", true)]);
    }

    [Test]
    public async Task A_recipe_that_has_the_tag_already_is_dropped_from_it()
    {
        var listed = new[] { CreateRecipe(1, "Soup"), CreateRecipe(2), CreateRecipe(3, "SOUP") };

        var read = Read(listed, [new("Soup", 2)], CreateTagAnswer("soup", 1, 2, 3));

        await Assert.That(read.Single().Label).IsEqualTo("Soup");
        await Assert.That(GetRecipeIds(read.Single())).IsEquivalentTo(GetIds(listed, 2));
    }

    [Test]
    public async Task A_recipe_never_passes_twenty_tags_and_its_suggestions_past_that_in_answer_order_are_dropped()
    {
        var full = Enumerable.Range(0, 19).Select(i => $"own {i}").ToArray();
        var listed = new[]
        {
            CreateRecipe(1, full),
            CreateRecipe(2, [.. full, "twenty"]),
            CreateRecipe(3),
            CreateRecipe(4),
        };

        var read = Read(
            listed,
            [],
            CreateTagAnswer("First", 1, 2, 3),
            CreateTagAnswer("Second", 1, 3, 4),
            CreateTagAnswer("Third", 4, 2)
        );

        await Assert
            .That(GetRecipeIds(read.Single(t => t.Label == "First")))
            .IsEquivalentTo(GetIds(listed, 1, 3));
        await Assert
            .That(GetRecipeIds(read.Single(t => t.Label == "Second")))
            .IsEquivalentTo(GetIds(listed, 3, 4));
        await Assert.That(read.Any(t => t.Label == "Third")).IsFalse();
        await Assert
            .That(read.SelectMany(t => t.Recipes).Count(r => r.Id == listed[1].Id))
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_new_tag_of_fewer_than_two_recipes_is_dropped_but_one_the_household_has_keeps_one_and_none_drops_it()
    {
        var read = Read(
            Plain,
            [new("Soup", 3), new("Pie", 2)],
            CreateTagAnswer("Lonely", 1),
            CreateTagAnswer("Soup", 2),
            CreateTagAnswer("Pie", 99),
            CreateTagAnswer("Salad", 1, 3)
        );

        await Assert
            .That(read.Select(t => t.Label))
            .IsEquivalentTo(["Soup", "Salad"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_new_tag_left_with_one_recipe_by_the_limit_of_twenty_is_dropped()
    {
        var listed = new[]
        {
            CreateRecipe(1, [.. Enumerable.Range(0, 20).Select(i => $"own {i}")]),
            CreateRecipe(2),
            CreateRecipe(3),
        };

        var read = Read(listed, [], CreateTagAnswer("Stew", 1, 2), CreateTagAnswer("Soup", 2, 3));

        await Assert.That(read.Select(t => t.Label)).IsEquivalentTo(["Soup"]);
    }

    [Test]
    public async Task At_most_twelve_new_tags_are_kept_the_first_twelve_answered_and_the_households_come_first()
    {
        var answer = Enumerable
            .Range(0, 13)
            .Select(i => CreateTagAnswer($"New {i}", 2 * i % 20 + 1, 2 * i % 20 + 2))
            .Append(CreateTagAnswer("Known", 5))
            .ToArray();

        var read = Read(Plain, [new("Known", 1)], answer);

        await Assert.That(read.Count).IsEqualTo(13);
        await Assert.That(read[0].Label).IsEqualTo("Known");
        await Assert.That(read[^1].Label).IsEqualTo("New 11");
        await Assert.That(read.Skip(1).All(t => t.IsNew)).IsTrue();
    }

    [Test]
    public async Task The_households_tags_come_first_in_the_households_order_then_new_ones_in_answer_order_and_recipes_in_the_cookbooks_order()
    {
        var read = Read(
            Plain,
            [new("Soup", 9), new("Weeknight", 4)],
            CreateTagAnswer("Salad", 9, 4),
            CreateTagAnswer("weeknight", 7),
            CreateTagAnswer("Pasta", 6, 5),
            CreateTagAnswer("soup", 3, 1)
        );

        await Assert
            .That(read.Select(t => t.Label))
            .IsEquivalentTo(["Soup", "Weeknight", "Salad", "Pasta"], CollectionOrdering.Matching);
        await Assert
            .That(GetRecipeIds(read[0]))
            .IsEquivalentTo(GetIds(Plain, 1, 3), CollectionOrdering.Matching);
        await Assert
            .That(GetRecipeIds(read[2]))
            .IsEquivalentTo(GetIds(Plain, 4, 9), CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_answer_with_nothing_usable_suggests_nothing()
    {
        await Assert.That(Read()).IsEmpty();
        await Assert.That(Read(CreateTagAnswer("Soup"))).IsEmpty();
    }
}
