using KungFood.Domain.RecipeComments;

namespace KungFood.Specs.Rules.RecipeComments;

public class RecipeCommentTexts
{
    private static RecipeComment CreateHappeningBy(Guid writer) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Needs more salt.",
            writer,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch
        );

    [Test]
    public async Task Text_is_trimmed_and_a_windows_line_break_becomes_a_line_feed_and_inner_breaks_stay()
    {
        await Assert
            .That(RecipeCommentRules.CleanText("  Lovely.\r\n\r\nMore salt.\n  "))
            .IsEqualTo("Lovely.\n\nMore salt.");
        await Assert.That(RecipeCommentRules.CleanText(null)).IsEqualTo("");
    }

    [Test]
    public async Task Nothing_but_white_space_is_blank()
    {
        await Assert
            .That(RecipeCommentRules.FindTextProblem(RecipeCommentRules.CleanText(" \r\n\t ")))
            .IsEqualTo(RecipeCommentProblem.Blank);
    }

    [Test]
    public async Task One_thousand_characters_are_fine_and_one_more_is_too_long()
    {
        await Assert.That(RecipeCommentRules.FindTextProblem(new string('a', 1000))).IsNull();
        await Assert
            .That(RecipeCommentRules.FindTextProblem(new string('a', 1001)))
            .IsEqualTo(RecipeCommentProblem.TooLong);
    }

    [Test]
    public async Task The_length_counts_after_trimming_and_a_line_break_counts_as_one()
    {
        var typed = "  " + new string('a', 499) + "\r\n" + new string('b', 500) + "  ";

        await Assert
            .That(RecipeCommentRules.FindTextProblem(RecipeCommentRules.CleanText(typed)))
            .IsNull();
    }

    [Test]
    public async Task The_writer_may_delete_it_and_so_may_the_household_that_has_the_cookbook_and_nobody_else()
    {
        var writer = Guid.NewGuid();
        var comment = CreateHappeningBy(writer);

        await Assert.That(RecipeCommentRules.MayDelete(comment, writer, false)).IsTrue();
        await Assert.That(RecipeCommentRules.MayDelete(comment, Guid.NewGuid(), true)).IsTrue();
        await Assert.That(RecipeCommentRules.MayDelete(comment, Guid.NewGuid(), false)).IsFalse();
    }
}
