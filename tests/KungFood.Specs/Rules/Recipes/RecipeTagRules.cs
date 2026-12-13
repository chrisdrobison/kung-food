using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class RecipeTagRules
{
    [Test]
    public async Task Tags_are_tidied_in_order_and_empty_ones_dropped()
    {
        var cleaned = RecipeTags.CleanAll(["  Weeknight ", "freezes   well", "", "  ", "one\npot"]);

        await Assert
            .That(cleaned)
            .IsEquivalentTo(
                ["Weeknight", "freezes well", "one pot"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task The_key_ignores_case_accents_and_extra_whitespace_and_nothing_else()
    {
        await Assert.That(TagKey.Of("Vegetarian")).IsEqualTo(TagKey.Of("vegetarian"));
        await Assert.That(TagKey.Of("  Crème   Brûlée ")).IsEqualTo("creme brulee");
        await Assert.That(TagKey.Of("Café")).IsEqualTo(TagKey.Of("CAFE"));
        await Assert.That(TagKey.Of("one pot")).IsNotEqualTo(TagKey.Of("onepot"));
    }

    [Test]
    public async Task A_tag_of_forty_characters_is_the_longest_and_one_over_is_at_fault()
    {
        await Assert.That(RecipeTags.FirstFault([new string('t', 40)])).IsNull();
        await Assert
            .That(RecipeTags.FirstFault(["fine", new string('t', 41)]))
            .IsEqualTo(new TagFault(1, TagProblem.TooLong));
    }

    [Test]
    public async Task More_than_twenty_tags_are_at_fault_and_empty_ones_do_not_count()
    {
        var twenty = Enumerable.Range(0, 20).Select(i => $"tag {i}").ToList();

        await Assert
            .That(RecipeTags.FirstFault(RecipeTags.CleanAll([.. twenty, "", " "])))
            .IsNull();
        await Assert
            .That(RecipeTags.FirstFault([.. twenty, "tag 20"]))
            .IsEqualTo(new TagFault(null, TagProblem.TooMany));
    }

    [Test]
    public async Task A_tag_with_a_comma_or_a_control_character_is_at_fault_but_a_line_break_is_only_whitespace()
    {
        await Assert
            .That(RecipeTags.FirstFault(["quick, easy"]))
            .IsEqualTo(new TagFault(0, TagProblem.HasComma));
        await Assert
            .That(RecipeTags.FirstFault(["bad\u0007bell"]))
            .IsEqualTo(new TagFault(0, TagProblem.HasControlCharacter));
        await Assert.That(RecipeTags.CleanAll(["one\npot"]).Single()).IsEqualTo("one pot");
    }

    [Test]
    public async Task Two_tags_that_differ_only_in_case_or_accents_are_a_duplicate()
    {
        await Assert
            .That(RecipeTags.FirstFault(["Vegetarian", "easy", "vegetarian"]))
            .IsEqualTo(new TagFault(2, TagProblem.Duplicate));
        await Assert
            .That(RecipeTags.FirstFault(["Crème", "creme"]))
            .IsEqualTo(new TagFault(1, TagProblem.Duplicate));
    }
}
