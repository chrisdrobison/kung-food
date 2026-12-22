using KungFood.Domain.Imports;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Imports;

public class DoubtingALine
{
    [Test]
    [Arguments("juice of ½ lemon", "no quantity and a fraction in the food")]
    [Arguments("Zest of 1 lemon", "no quantity and a digit in the line")]
    [Arguments("2 x large eggs", "the food starts with x and a space")]
    [Arguments("2 × large eggs", "the food starts with × and a space")]
    [Arguments("2 x 400 tins chickpeas", "a size with no unit is not a pack")]
    [Arguments("2 cups 00 flour", "a digit in the food")]
    [Arguments("7-spice mix", "a digit that is part of a name is still flagged")]
    [Arguments("Salt, 1 pinch", "a number in the line and no quantity")]
    [Arguments("Oil ⅔ cup", "a fraction glyph in the line and no quantity")]
    public async Task A_line_that_was_read_but_looks_wrong_is_doubtful(string text, string because)
    {
        var line = ImportDraftLine.From(text);

        await Assert.That(line.Unsure).IsFalse().Because("it was read");
        await Assert.That(line.Doubtful).IsTrue().Because(because);
    }

    [Test]
    [Arguments("Salt")]
    [Arguments("a good handful of parsley")]
    [Arguments("Olive oil, for frying")]
    [Arguments("Salt, to taste")]
    [Arguments("2 eggs")]
    [Arguments("1 (14 oz) can tomatoes")]
    [Arguments("2 x 400g tins chickpeas, drained")]
    [Arguments("2 xtra large eggs")]
    [Arguments("1 cup flour, plus extra for dusting")]
    public async Task A_normal_line_is_not_doubtful_even_with_no_quantity(string text)
    {
        var line = ImportDraftLine.From(text);

        await Assert.That(line.Unsure).IsFalse();
        await Assert.That(line.Doubtful).IsFalse();
    }

    [Test]
    public async Task A_line_the_parser_could_not_read_is_unsure_and_not_doubtful()
    {
        var line = ImportDraftLine.From("???");

        await Assert.That(line.Unsure).IsTrue();
        await Assert.That(line.Doubtful).IsFalse();
    }

    [Test]
    public async Task The_multiplied_pack_is_read_exactly_as_a_count_with_the_pack_in_the_note_and_is_not_doubtful()
    {
        var line = ImportDraftLine.From("2 x 400g tins chickpeas, drained");

        await Assert.That(line.Quantity).IsEqualTo(Quantity.Exact(new Rational(2)));
        await Assert.That(line.Food).IsEqualTo("chickpeas");
        await Assert.That(line.Note).IsEqualTo("400g tins, drained");
        await Assert.That(line.Doubtful).IsFalse();
    }

    [Test]
    public async Task The_three_example_lines_of_the_issue_are_marked_as_expected_in_a_draft()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Stew",
                Ingredients =
                [
                    "2 x 400g tins chickpeas, drained",
                    "juice of ½ lemon",
                    "a good handful of parsley",
                ],
                StepSections = [new(null, ["Cook."])],
                Method = ExtractionSource.JsonLd,
            }
        )!;

        var lines = draft.IngredientGroups.Single().Lines;

        await Assert.That(lines.Select(line => line.Doubtful)).IsEquivalentTo([false, true, false]);
        await Assert.That(lines.Any(line => line.Unsure)).IsFalse();
        await Assert.That(draft.HasAiMarks).IsFalse();
    }
}
