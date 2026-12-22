using KungFood.Domain.Cookbooks;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Cookbooks;

public class SuggestingSections
{
    private static readonly DateTimeOffset At = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Soups = Guid.NewGuid();
    private static readonly Guid Bakes = Guid.NewGuid();

    // Recipes 1 to 20 are listed; the cookbook holds them in no section.
    private static readonly Guid[] Listed =
    [
        .. Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()),
    ];

    private static Cookbook CreateCookbook(params CookbookSection[] sections) =>
        new(Guid.NewGuid(), "Weeknights", null, At, At, Listed, sections);

    private static CookbookSection CreateEmptySection(Guid id, string name) => new(id, name, []);

    private static SuggestedSectionAnswer CreateSectionAnswer(string name, params int[] numbers) =>
        new(name, numbers);

    private static IReadOnlyList<SuggestedSection> Read(
        Cookbook book,
        params SuggestedSectionAnswer[] answer
    ) => SectionSuggestionReading.Read(book, Listed, new SectionSuggestionAnswer(answer));

    private static Guid[] CreateRecipeIds(params int[] numbers) =>
        [.. numbers.Select(n => Listed[n - 1])];

    [Test]
    public async Task A_name_with_the_key_of_a_section_the_cookbook_has_means_that_section_in_its_own_spelling()
    {
        var read = Read(
            CreateCookbook(
                CreateEmptySection(Soups, "Soups"),
                CreateEmptySection(Bakes, "Café Bakes")
            ),
            CreateSectionAnswer("  SOUPS ", 1, 2),
            CreateSectionAnswer("cafe bakes", 3)
        );

        await Assert.That(read.Select(s => s.SectionId)).IsEquivalentTo([(Guid?)Soups, Bakes]);
        await Assert.That(read.Select(s => s.Name)).IsEquivalentTo(["Soups", "Café Bakes"]);
        await Assert.That(read[0].RecipeIds).IsEquivalentTo(CreateRecipeIds(1, 2));
        await Assert.That(read[1].RecipeIds).IsEquivalentTo(CreateRecipeIds(3));
    }

    [Test]
    public async Task Sections_the_cookbook_has_come_first_in_its_order_then_new_ones_in_the_order_answered_and_recipes_in_the_cookbooks_order()
    {
        var read = Read(
            CreateCookbook(CreateEmptySection(Soups, "Soups"), CreateEmptySection(Bakes, "Bakes")),
            CreateSectionAnswer("Salads", 9, 4),
            CreateSectionAnswer("Bakes", 7),
            CreateSectionAnswer("Pasta", 6, 5),
            CreateSectionAnswer("Soups", 3, 1)
        );

        await Assert
            .That(read.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Bakes", "Salads", "Pasta"], CollectionOrdering.Matching);
        await Assert
            .That(read[0].RecipeIds)
            .IsEquivalentTo(CreateRecipeIds(1, 3), CollectionOrdering.Matching);
        await Assert
            .That(read[2].RecipeIds)
            .IsEquivalentTo(CreateRecipeIds(4, 9), CollectionOrdering.Matching);
        await Assert.That(read[3].SectionId).IsNull();
        await Assert
            .That(read[3].RecipeIds)
            .IsEquivalentTo(CreateRecipeIds(5, 6), CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_number_not_in_the_list_is_dropped_and_a_recipe_named_twice_stays_where_it_was_named_first()
    {
        var read = Read(
            CreateCookbook(),
            CreateSectionAnswer("Soups", 0, 1, 2, 21, -3),
            CreateSectionAnswer("Salads", 2, 3, 4),
            CreateSectionAnswer("Soups again", 1, 5, 6)
        );

        await Assert
            .That(read.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Salads", "Soups again"], CollectionOrdering.Matching);
        await Assert.That(read[0].RecipeIds).IsEquivalentTo(CreateRecipeIds(1, 2));
        await Assert.That(read[1].RecipeIds).IsEquivalentTo(CreateRecipeIds(3, 4));
        await Assert.That(read[2].RecipeIds).IsEquivalentTo(CreateRecipeIds(5, 6));
    }

    [Test]
    public async Task A_section_whose_name_is_blank_or_too_long_is_dropped_and_does_not_take_its_recipes_from_a_later_one()
    {
        var read = Read(
            CreateCookbook(),
            CreateSectionAnswer("   ", 1, 2),
            CreateSectionAnswer(new string('a', 81), 3, 4),
            CreateSectionAnswer("Soups", 1, 2),
            CreateSectionAnswer("Salads", 3, 4)
        );

        await Assert
            .That(read.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Salads"], CollectionOrdering.Matching);
        await Assert.That(read[0].RecipeIds).IsEquivalentTo(CreateRecipeIds(1, 2));
        await Assert.That(read[1].RecipeIds).IsEquivalentTo(CreateRecipeIds(3, 4));
    }

    [Test]
    public async Task A_name_is_cleaned_and_two_answers_with_one_key_are_one_section_in_the_first_spelling()
    {
        var read = Read(
            CreateCookbook(),
            CreateSectionAnswer("  Main   Dishes ", 1),
            CreateSectionAnswer("main dishes", 2, 3)
        );

        await Assert.That(read.Count).IsEqualTo(1);
        await Assert.That(read[0].Name).IsEqualTo("Main Dishes");
        await Assert.That(read[0].RecipeIds).IsEquivalentTo(CreateRecipeIds(1, 2, 3));
    }

    [Test]
    public async Task A_new_section_of_fewer_than_two_recipes_is_dropped_with_its_recipes_but_one_the_cookbook_has_keeps_one()
    {
        var read = Read(
            CreateCookbook(CreateEmptySection(Soups, "Soups"), CreateEmptySection(Bakes, "Bakes")),
            CreateSectionAnswer("Lonely", 1),
            CreateSectionAnswer("Soups", 2),
            CreateSectionAnswer("Bakes", 99),
            CreateSectionAnswer("Salads", 1, 3, 4)
        );

        await Assert
            .That(read.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Salads"], CollectionOrdering.Matching);
        await Assert.That(read[1].RecipeIds).IsEquivalentTo(CreateRecipeIds(3, 4));
        await Assert.That(read.SelectMany(s => s.RecipeIds)).DoesNotContain(Listed[0]);
    }

    [Test]
    public async Task At_most_twelve_new_sections_are_kept_the_first_twelve_answered()
    {
        var listed = Enumerable.Range(0, 26).Select(_ => Guid.NewGuid()).ToArray();
        var pairs = Enumerable
            .Range(0, 13)
            .Select(i => CreateSectionAnswer($"Section {i}", 2 * i + 1, 2 * i + 2))
            .ToArray();

        var read = SectionSuggestionReading.Read(
            new Cookbook(Guid.NewGuid(), "Big", null, At, At, listed, []),
            listed,
            new SectionSuggestionAnswer(pairs)
        );

        await Assert.That(read.Count).IsEqualTo(12);
        await Assert.That(read[^1].Name).IsEqualTo("Section 11");
    }

    [Test]
    public async Task A_cookbook_never_ends_with_more_than_fifty_sections()
    {
        var held = Enumerable
            .Range(0, 49)
            .Select(i => CreateEmptySection(Guid.NewGuid(), $"Held {i}"))
            .ToArray();

        var read = Read(
            CreateCookbook(held),
            CreateSectionAnswer("One", 1, 2),
            CreateSectionAnswer("Two", 3, 4),
            CreateSectionAnswer("Held 3", 5)
        );

        await Assert
            .That(read.Select(s => s.Name))
            .IsEquivalentTo(["Held 3", "One"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_cookbook_with_fifty_sections_gets_no_new_one()
    {
        var held = Enumerable
            .Range(0, 50)
            .Select(i => CreateEmptySection(Guid.NewGuid(), $"Held {i}"))
            .ToArray();

        var read = Read(CreateCookbook(held), CreateSectionAnswer("One", 1, 2));

        await Assert.That(read).IsEmpty();
    }

    [Test]
    public async Task An_answer_with_nothing_usable_suggests_nothing()
    {
        await Assert.That(Read(CreateCookbook())).IsEmpty();
        await Assert.That(Read(CreateCookbook(), CreateSectionAnswer("Soups"))).IsEmpty();
    }
}
