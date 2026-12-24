using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class CountingLinesToCheck
{
    private static ImportDraft CreateDraft(params ImportDraftLine[][] groups) =>
        new()
        {
            Method = ExtractionSource.JsonLd,
            Completeness = new CompletenessScore(true, true, true, false),
            IngredientGroups = [.. groups.Select(g => new ImportDraftIngredientGroup(null, g))],
        };

    private static readonly ImportDraftLine Plain = ImportDraftLine.From("2 cups flour");
    private static readonly ImportDraftLine Unsure = ImportDraftLine.From("???");
    private static readonly ImportDraftLine Doubtful = ImportDraftLine.From("2 x large eggs");
    private static readonly ImportDraftLine Suggested = Plain with { SuggestedByAi = true };

    [Test]
    public async Task Unsure_doubtful_and_suggested_lines_of_every_group_are_to_check()
    {
        var draft = CreateDraft([Plain, Unsure, Plain], [Doubtful, Plain, Suggested, Plain]);

        await Assert.That(draft.LinesToCheck).IsEqualTo(3);
    }

    [Test]
    public async Task A_line_that_is_both_doubtful_and_suggested_is_counted_once()
    {
        var draft = CreateDraft([Doubtful with { SuggestedByAi = true }]);

        await Assert.That(draft.LinesToCheck).IsEqualTo(1);
    }

    [Test]
    public async Task A_draft_of_plain_lines_has_none_to_check()
    {
        await Assert.That(CreateDraft([Plain, Plain]).LinesToCheck).IsEqualTo(0);
    }
}
