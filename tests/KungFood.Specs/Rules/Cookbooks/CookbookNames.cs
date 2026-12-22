using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Cookbooks;

public class CookbookNames
{
    private static Cookbook CreateCookbook(string name) =>
        new(Guid.NewGuid(), name, null, default, default, []);

    [Test]
    public async Task A_name_is_trimmed_and_its_inner_whitespace_collapsed()
    {
        await Assert
            .That(CookbookRules.CleanName("  Grandma's \n  favourites "))
            .IsEqualTo("Grandma's favourites");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("\n\t")]
    public async Task A_name_with_nothing_in_it_is_blank(string? typed)
    {
        await Assert
            .That(CookbookRules.FindNameProblem(CookbookRules.CleanName(typed)))
            .IsEqualTo(CookbookNameProblem.Blank);
    }

    [Test]
    public async Task A_name_of_eighty_characters_is_the_longest_counted_after_cleaning()
    {
        var edge = new string('n', 80);

        await Assert.That(CookbookRules.FindNameProblem(edge)).IsNull();
        await Assert
            .That(CookbookRules.FindNameProblem(CookbookRules.CleanName($"  {edge}  ")))
            .IsNull();
        await Assert
            .That(CookbookRules.FindNameProblem(edge + "n"))
            .IsEqualTo(CookbookNameProblem.TooLong);
    }

    [Test]
    [Arguments("CRÈME BRÛLÉE")]
    [Arguments("creme brulee")]
    [Arguments("  crème   brûlée ")]
    public async Task Names_that_differ_only_in_case_accents_or_spacing_have_one_key(string other)
    {
        await Assert
            .That(CreateCookbook(other).NameKey)
            .IsEqualTo(CreateCookbook("Crème brûlée").NameKey);
    }

    [Test]
    public async Task A_name_with_another_word_has_another_key()
    {
        await Assert
            .That(CreateCookbook("creme brulees").NameKey)
            .IsNotEqualTo(CreateCookbook("creme brulee").NameKey);
    }

    [Test]
    public async Task The_name_key_is_the_one_tags_use()
    {
        await Assert
            .That(CreateCookbook("  Crème   Brûlée ").NameKey)
            .IsEqualTo(TagKey.BuildTagKey("creme brulee"));
    }

    [Test]
    public async Task A_section_name_has_the_same_key_as_a_cookbook_name()
    {
        var section = new CookbookSection(Guid.NewGuid(), "  Crème   Brûlée ", []);

        await Assert.That(section.NameKey).IsEqualTo(CreateCookbook("creme brulee").NameKey);
    }
}
