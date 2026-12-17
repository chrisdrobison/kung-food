using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class AcceptingSuggestedSections
{
    private static readonly DateTimeOffset At = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly Guid InSoups = Guid.NewGuid();
    private static readonly Guid Soups = Guid.NewGuid();
    private static readonly Guid Outside = Guid.NewGuid();

    private static readonly Cookbook Book = new(
        Guid.NewGuid(),
        "Weeknights",
        null,
        At,
        At,
        [A, B, C],
        [new CookbookSection(Soups, "Soups", [InSoups])]
    );

    private static SuggestedSection Section(Guid? id, params Guid[] recipes) =>
        new(id, "Name", recipes);

    [Test]
    public async Task New_sections_and_sections_the_cookbook_has_each_with_recipes_in_no_section_are_accepted()
    {
        await Assert.That(CookbookRules.IsSuggestionFor([Section(null, A, B)], Book)).IsTrue();
        await Assert
            .That(CookbookRules.IsSuggestionFor([Section(Soups, C), Section(null, A)], Book))
            .IsTrue();
        await Assert
            .That(CookbookRules.IsSuggestionFor([Section(null, A), Section(null, B)], Book))
            .IsTrue();
    }

    [Test]
    public async Task No_section_and_a_section_with_no_recipe_are_refused()
    {
        await Assert.That(CookbookRules.IsSuggestionFor([], Book)).IsFalse();
        await Assert.That(CookbookRules.IsSuggestionFor([Section(null)], Book)).IsFalse();
        await Assert
            .That(CookbookRules.IsSuggestionFor([Section(null, A), Section(Soups)], Book))
            .IsFalse();
    }

    [Test]
    public async Task A_recipe_the_cookbook_lacks_or_has_in_a_section_or_that_is_named_twice_is_refused()
    {
        await Assert.That(CookbookRules.IsSuggestionFor([Section(null, Outside)], Book)).IsFalse();
        await Assert.That(CookbookRules.IsSuggestionFor([Section(null, InSoups)], Book)).IsFalse();
        await Assert.That(CookbookRules.IsSuggestionFor([Section(null, A, A)], Book)).IsFalse();
        await Assert
            .That(CookbookRules.IsSuggestionFor([Section(null, A), Section(Soups, A)], Book))
            .IsFalse();
    }

    [Test]
    public async Task A_section_id_the_cookbook_lacks_or_that_is_used_twice_is_refused()
    {
        await Assert.That(CookbookRules.IsSuggestionFor([Section(Outside, A)], Book)).IsFalse();
        await Assert
            .That(CookbookRules.IsSuggestionFor([Section(Soups, A), Section(Soups, B)], Book))
            .IsFalse();
    }
}
