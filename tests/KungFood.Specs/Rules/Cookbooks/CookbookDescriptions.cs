using KungFood.Domain.Cookbooks;

namespace KungFood.Specs.Rules.Cookbooks;

public class CookbookDescriptions
{
    [Test]
    public async Task A_description_is_trimmed_and_its_inner_whitespace_kept()
    {
        await Assert
            .That(CookbookRules.CleanDescription("  Done in\nthirty  minutes "))
            .IsEqualTo("Done in\nthirty  minutes");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task A_description_with_nothing_in_it_is_none(string? typed)
    {
        await Assert.That(CookbookRules.CleanDescription(typed)).IsNull();
    }
}
