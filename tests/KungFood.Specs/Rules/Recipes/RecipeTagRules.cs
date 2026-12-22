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
        await Assert
            .That(TagKey.BuildTagKey("Vegetarian"))
            .IsEqualTo(TagKey.BuildTagKey("vegetarian"));
        await Assert.That(TagKey.BuildTagKey("  Crème   Brûlée ")).IsEqualTo("creme brulee");
        await Assert.That(TagKey.BuildTagKey("Café")).IsEqualTo(TagKey.BuildTagKey("CAFE"));
        await Assert.That(TagKey.BuildTagKey("one pot")).IsNotEqualTo(TagKey.BuildTagKey("onepot"));
    }

    [Test]
    public async Task A_tag_of_forty_characters_is_the_longest_and_one_over_is_at_fault()
    {
        await Assert.That(RecipeTags.FindFirstFault([new string('t', 40)])).IsNull();
        await Assert
            .That(RecipeTags.FindFirstFault(["fine", new string('t', 41)]))
            .IsEqualTo(new TagFault(1, TagProblem.TooLong));
    }

    [Test]
    public async Task More_than_twenty_tags_are_at_fault_and_empty_ones_do_not_count()
    {
        var twenty = Enumerable.Range(0, 20).Select(i => $"tag {i}").ToList();

        await Assert
            .That(RecipeTags.FindFirstFault(RecipeTags.CleanAll([.. twenty, "", " "])))
            .IsNull();
        await Assert
            .That(RecipeTags.FindFirstFault([.. twenty, "tag 20"]))
            .IsEqualTo(new TagFault(null, TagProblem.TooMany));
    }

    [Test]
    public async Task A_tag_with_a_comma_or_a_control_character_is_at_fault_but_a_line_break_is_only_whitespace()
    {
        await Assert
            .That(RecipeTags.FindFirstFault(["quick, easy"]))
            .IsEqualTo(new TagFault(0, TagProblem.HasComma));
        await Assert
            .That(RecipeTags.FindFirstFault(["bad\u0007bell"]))
            .IsEqualTo(new TagFault(0, TagProblem.HasControlCharacter));
        await Assert.That(RecipeTags.CleanAll(["one\npot"]).Single()).IsEqualTo("one pot");
    }

    [Test]
    public async Task Two_tags_that_differ_only_in_case_or_accents_are_a_duplicate()
    {
        await Assert
            .That(RecipeTags.FindFirstFault(["Vegetarian", "easy", "vegetarian"]))
            .IsEqualTo(new TagFault(2, TagProblem.Duplicate));
        await Assert
            .That(RecipeTags.FindFirstFault(["Crème", "creme"]))
            .IsEqualTo(new TagFault(1, TagProblem.Duplicate));
    }

    [Test]
    public async Task Renaming_a_tag_puts_the_new_label_where_the_old_one_was()
    {
        var renamed = RecipeTags.Rename(
            ["quick", "Dinner", "spicy"],
            TagKey.BuildTagKey("dinner"),
            "supper"
        );

        await Assert
            .That(renamed)
            .IsEquivalentTo(
                ["quick", "supper", "spicy"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Renaming_a_tag_to_one_the_recipe_has_leaves_that_one_once_with_its_own_spelling()
    {
        var renamed = RecipeTags.Rename(
            ["Dinner", "quick", "supper"],
            TagKey.BuildTagKey("dinner"),
            "Supper"
        );

        await Assert
            .That(renamed)
            .IsEquivalentTo(
                ["quick", "supper"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Renaming_a_tag_to_its_own_key_changes_only_its_spelling()
    {
        var renamed = RecipeTags.Rename(
            ["quick", "dinner"],
            TagKey.BuildTagKey("dinner"),
            "Dinner"
        );

        await Assert
            .That(renamed)
            .IsEquivalentTo(
                ["quick", "Dinner"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_recipe_without_the_tag_is_left_as_it_is()
    {
        var tags = new[] { "quick", "spicy" };

        await Assert
            .That(RecipeTags.Rename(tags, TagKey.BuildTagKey("dinner"), "supper"))
            .IsEquivalentTo(tags, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(null, TagProblem.Blank)]
    [Arguments("  \n ", TagProblem.Blank)]
    [Arguments("a, b", TagProblem.HasComma)]
    [Arguments("bad\u0007bell", TagProblem.HasControlCharacter)]
    public async Task A_new_name_that_is_blank_has_a_comma_or_a_control_character_is_at_fault(
        string? typed,
        TagProblem problem
    ) => await Assert.That(RecipeTags.FindNameFault(typed)).IsEqualTo(problem);

    [Test]
    public async Task A_new_name_of_forty_characters_is_the_longest()
    {
        await Assert.That(RecipeTags.FindNameFault(new string('t', 40))).IsNull();
        await Assert
            .That(RecipeTags.FindNameFault(new string('t', 41)))
            .IsEqualTo(TagProblem.TooLong);
    }

    [Test]
    public async Task Adding_tags_puts_them_after_the_recipes_own_and_leaves_out_one_it_has_by_key_or_an_earlier_one_has()
    {
        var added = RecipeTags.Add(
            ["quick", "Dinner"],
            ["DINNER", "Soup", "soup", "Crème", "creme"]
        );

        await Assert
            .That(added)
            .IsEquivalentTo(
                ["quick", "Dinner", "Soup", "Crème"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Adding_what_a_recipe_has_changes_nothing_and_a_recipe_may_end_with_twenty_tags_but_not_more()
    {
        var nineteen = Enumerable.Range(0, 19).Select(i => $"tag {i}").ToList();

        await Assert.That(RecipeTags.Add(nineteen, ["TAG 3"])).IsEquivalentTo(nineteen);
        await Assert.That(RecipeTags.Add(nineteen, ["last"])!.Count).IsEqualTo(20);
        await Assert.That(RecipeTags.Add(nineteen, ["one", "two"])).IsNull();
    }
}
