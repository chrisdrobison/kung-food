using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Kitchen;

namespace KungFood.Interactors.Recipes;

/// <summary>Reads the ingredient lines an assistant wrote with the parser the pasted-text import uses, so the editor's typed parts come from code and never from the assistant.</summary>
internal static class AssistantRecipeLines
{
    public static (
        IReadOnlyList<IngredientGroupInput> Drafts,
        IReadOnlyList<ImportDraftIngredientGroup> Read,
        IReadOnlyList<UnsureLine> Unsure
    ) Read(IReadOnlyList<AssistantIngredientGroup> groups)
    {
        var drafts = new List<IngredientGroupInput>();
        var read = new List<ImportDraftIngredientGroup>();
        var unsure = new List<UnsureLine>();
        for (var g = 0; g < groups.Count; g++)
        {
            var lines = (groups[g].Lines ?? [])
                .Select(text => (text ?? "").Trim())
                .Select(text => text.Length == 0 ? null : ImportDraftLine.From(text))
                .ToList();
            drafts.Add(
                new IngredientGroupInput(
                    groups[g].Name,
                    [
                        .. lines.Select(line =>
                            line is null
                                ? new IngredientLineInput("", null, null, null, null, null)
                                : ToLineDraft(line)
                        ),
                    ]
                )
            );
            read.Add(
                new ImportDraftIngredientGroup(groups[g].Name, [.. lines.OfType<ImportDraftLine>()])
            );
            unsure.AddRange(
                lines
                    .OfType<ImportDraftLine>()
                    .Where(line => line.Unsure)
                    .Select(line => new UnsureLine(g + 1, groups[g].Name, line.Text))
            );
        }
        return (drafts, read, unsure);
    }

    private static IngredientLineInput ToLineDraft(ImportDraftLine line)
    {
        if (line.Quantity is not { Kind: QuantityKind.Exact or QuantityKind.Range } quantity)
            return new IngredientLineInput(line.Text, null, null, null, line.Food, line.Note);

        return new IngredientLineInput(
            line.Text,
            (long)quantity.Lo.Numerator,
            (long)quantity.Lo.Denominator,
            quantity.Unit?.Code,
            line.Food,
            line.Note,
            quantity.Hi is { } hi ? (long)hi.Numerator : null,
            quantity.Hi is { } high ? (long)high.Denominator : null
        );
    }
}
