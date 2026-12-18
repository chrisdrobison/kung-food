using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class AcceptingSuggestedTags
{
    private static readonly DateTimeOffset At = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();

    // A is in no section, B and C are in a section: every recipe of the cookbook counts.
    private static readonly Cookbook Book = new(
        Guid.NewGuid(),
        "Weeknights",
        null,
        At,
        At,
        [A],
        [new(Guid.NewGuid(), "Soups", [B, C])]
    );

    private static bool Fits(params AcceptedTag[] tags) =>
        CookbookRules.IsTagSuggestionFor(tags, Book);

    [Test]
    public async Task Tags_on_recipes_of_the_cookbook_in_a_section_or_not_fit_it()
    {
        await Assert
            .That(Fits(new AcceptedTag("Soup", [A, B]), new AcceptedTag("Quick", [C])))
            .IsTrue();
    }

    [Test]
    public async Task No_tag_a_tag_with_no_recipe_a_recipe_twice_in_a_tag_or_a_recipe_not_in_the_cookbook_does_not_fit()
    {
        await Assert.That(Fits()).IsFalse();
        await Assert
            .That(Fits(new AcceptedTag("Soup", [A]), new AcceptedTag("Quick", [])))
            .IsFalse();
        await Assert.That(Fits(new AcceptedTag("Soup", [A, B, A]))).IsFalse();
        await Assert.That(Fits(new AcceptedTag("Soup", [A, Elsewhere]))).IsFalse();
    }

    [Test]
    public async Task A_recipe_in_two_tags_is_fine()
    {
        await Assert
            .That(Fits(new AcceptedTag("Soup", [A]), new AcceptedTag("Quick", [A])))
            .IsTrue();
    }
}
