using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Pantry;

public class GuardingSubstituteSuggestions
{
    private static readonly Guid SourCreamLine = Guid.Parse("00000000-0000-4000-8000-000000000001");
    private static readonly Guid CreamLine = Guid.Parse("00000000-0000-4000-8000-000000000002");

    private static readonly FoodCatalogue Catalogue = new([
        new Food("sour-cream", "Sour cream", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("cream", "Cream", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("yogurt", "Yogurt", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("milk", "Milk", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("lemon-juice", "Lemon juice", [], FoodCategory.Fruit, FoodAisle.Produce),
        new Food("butter", "Butter", [], FoodCategory.Dairy, FoodAisle.DairyAndEggs),
        new Food("flour", "Flour", [], FoodCategory.Grain, FoodAisle.GrainsAndPasta),
    ]);

    private static readonly IReadOnlyList<SubstituteLine> Asked =
    [
        new(1, SourCreamLine, "sour-cream"),
        new(2, CreamLine, "cream"),
    ];

    private static readonly IReadOnlySet<string> OnHand = new HashSet<string>
    {
        "yogurt",
        "milk",
        "lemon-juice",
        "butter",
    };

    private static SubstituteSuggestionItem CreateSuggestionItem(
        int line,
        string sentence,
        params string[] foods
    ) => new(line, foods, sentence);

    private static IReadOnlyList<SubstituteSuggestion> Read(
        params SubstituteSuggestionItem[] items
    ) =>
        SubstituteSuggestions.Read(new SubstituteSuggestionAnswer(items), Asked, OnHand, Catalogue);

    [Test]
    public async Task A_suggestion_names_catalogue_foods_on_hand_in_the_models_order_with_its_sentence()
    {
        var read = Read(
            CreateSuggestionItem(1, "The sauce will be sharper.", "milk", "Lemon juices")
        );

        var only = read.Single();
        await Assert.That(only.LineId).IsEqualTo(SourCreamLine);
        await Assert.That(only.Foods).IsEquivalentTo(["Milk", "Lemon juice"]);
        await Assert.That(only.Sentence).IsEqualTo("The sauce will be sharper.");
    }

    [Test]
    public async Task A_suggestion_with_a_food_the_catalogue_does_not_know_or_that_is_not_on_hand_is_dropped_whole()
    {
        var read = Read(
            CreateSuggestionItem(1, "It works.", "yogurt", "unicorn dust"),
            CreateSuggestionItem(2, "It works.", "milk", "flour")
        );

        await Assert.That(read).IsEmpty();
    }

    [Test]
    public async Task A_suggestion_with_no_food_or_more_than_three_is_dropped_whole()
    {
        var read = Read(
            CreateSuggestionItem(1, "It works."),
            CreateSuggestionItem(2, "It works.", "yogurt", "milk", "lemon juice", "butter")
        );

        await Assert.That(read).IsEmpty();
    }

    [Test]
    public async Task A_suggestion_for_a_line_that_was_not_asked_about_is_dropped()
    {
        var read = Read(
            CreateSuggestionItem(0, "It works.", "milk"),
            CreateSuggestionItem(3, "It works.", "milk")
        );

        await Assert.That(read).IsEmpty();
    }

    [Test]
    public async Task The_first_suggestion_for_a_line_is_the_only_one_taken_even_when_it_is_dropped()
    {
        var read = Read(
            CreateSuggestionItem(1, "First.", "yogurt"),
            CreateSuggestionItem(1, "Second.", "milk"),
            CreateSuggestionItem(2, "First.", "flour"),
            CreateSuggestionItem(2, "Second.", "milk")
        );

        await Assert.That(read.Select(s => s.LineId)).IsEquivalentTo([SourCreamLine]);
        await Assert.That(read.Single().Sentence).IsEqualTo("First.");
    }

    [Test]
    public async Task The_answers_come_in_the_order_of_the_lines_asked()
    {
        var read = Read(
            CreateSuggestionItem(2, "Richer.", "butter"),
            CreateSuggestionItem(1, "Sharper.", "yogurt")
        );

        await Assert
            .That(read.Select(s => s.LineId))
            .IsEquivalentTo([SourCreamLine, CreamLine], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_suggestion_naming_the_food_the_line_is_for_is_dropped_and_a_food_named_twice_appears_once()
    {
        var onHandWithSourCream = new HashSet<string>(OnHand) { "sour-cream" };

        var read = SubstituteSuggestions.Read(
            new SubstituteSuggestionAnswer([
                CreateSuggestionItem(1, "It works.", "yogurt", "sour cream"),
                CreateSuggestionItem(2, "Richer.", "milk", "Milk", "butter"),
            ]),
            Asked,
            onHandWithSourCream,
            Catalogue
        );

        await Assert.That(read.Select(s => s.LineId)).IsEquivalentTo([CreamLine]);
        await Assert.That(read.Single().Foods).IsEquivalentTo(["Milk", "Butter"]);
    }

    [Test]
    [Arguments("  The sauce will be sharper.  ", "The sauce will be sharper.")]
    [Arguments("", null)]
    [Arguments("   ", null)]
    [Arguments("The sauce will be sharper", null)]
    [Arguments("Use 2 cups.", null)]
    [Arguments("Use two cups, 1 more.", null)]
    public async Task A_sentence_is_trimmed_and_dropped_when_empty_without_a_full_stop_or_holding_a_digit(
        string given,
        string? kept
    )
    {
        var read = Read(CreateSuggestionItem(1, given, "yogurt"));

        await Assert.That(read.Single().Foods).IsEquivalentTo(["Yogurt"]);
        await Assert.That(read.Single().Sentence).IsEqualTo(kept);
    }

    [Test]
    public async Task A_sentence_of_90_characters_is_kept_and_one_of_91_is_dropped_with_the_foods_kept()
    {
        var ninety = new string('a', 89) + ".";
        var ninetyOne = new string('a', 90) + ".";

        var read = Read(
            CreateSuggestionItem(1, ninety, "yogurt"),
            CreateSuggestionItem(2, ninetyOne, "milk")
        );

        await Assert.That(read[0].Sentence).IsEqualTo(ninety);
        await Assert.That(read[1].Sentence).IsNull();
        await Assert.That(read[1].Foods).IsEquivalentTo(["Milk"]);
    }
}
