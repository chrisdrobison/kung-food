using System.Numerics;
using System.Text.Json;
using KungFood.Domain.Imports;
using KungFood.Kitchen;

namespace KungFood.DataSources.Postgres.Imports;

/// <summary>Writes an import's draft as the JSON kept on its row and reads it back exactly.</summary>
internal static class ImportDraftSnapshots
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Write(ImportDraft draft) =>
        JsonSerializer.Serialize(
            new ImportDraftSnapshot(
                draft.Title,
                [
                    .. draft.IngredientGroups.Select(g => new ImportDraftIngredientGroupSnapshot(
                        g.Name,
                        [.. g.Lines.Select(ToSnapshot)]
                    )),
                ],
                [
                    .. draft.StepGroups.Select(g => new ImportDraftStepGroupSnapshot(
                        g.Name,
                        [.. g.Steps]
                    )),
                ],
                [.. draft.Notes],
                draft.Yield,
                draft.PrepTime,
                draft.CookTime,
                draft.TotalTime,
                draft.ImageUrl,
                draft.Author,
                draft.SourceUrl,
                draft.Method.ToString(),
                draft.Completeness.HasName,
                draft.Completeness.HasIngredients,
                draft.Completeness.HasSteps,
                draft.Completeness.HasImage,
                draft.AiFilled.Title,
                draft.AiFilled.Ingredients,
                draft.AiFilled.Steps,
                [.. draft.AiModels],
                draft.Unsplit,
                [
                    .. draft.Duplicates.Select(d => new ImportDuplicateSnapshot(
                        d.RecipeId,
                        d.Title,
                        d.Reason.ToString()
                    )),
                ],
                [.. draft.SuggestedTags]
            ),
            Options
        );

    public static ImportDraft Read(string json)
    {
        var snapshot = JsonSerializer.Deserialize<ImportDraftSnapshot>(json, Options)
            ?? throw new InvalidOperationException("A stored import draft is empty.");
        return new ImportDraft
        {
            Title = snapshot.Title,
            IngredientGroups =
            [
                .. (snapshot.IngredientGroups ?? []).Select(g => new ImportDraftIngredientGroup(
                    g.Name,
                    [.. (g.Lines ?? []).Select(ToLine)]
                )),
            ],
            StepGroups =
            [
                .. (snapshot.StepGroups ?? []).Select(g => new ImportDraftStepGroup(
                    g.Name,
                    [.. g.Steps ?? []]
                )),
            ],
            Notes = [.. snapshot.Notes ?? []],
            SuggestedTags = [.. snapshot.SuggestedTags ?? []],
            Yield = snapshot.Yield,
            PrepTime = snapshot.PrepTime,
            CookTime = snapshot.CookTime,
            TotalTime = snapshot.TotalTime,
            ImageUrl = snapshot.ImageUrl,
            Author = snapshot.Author,
            SourceUrl = snapshot.SourceUrl,
            Method = Enum.TryParse<ExtractionSource>(snapshot.Method, out var method)
                ? method
                : ExtractionSource.JsonLd,
            Completeness = new CompletenessScore(
                snapshot.HasName,
                snapshot.HasIngredients,
                snapshot.HasSteps,
                snapshot.HasImage
            ),
            AiFilled = new AiFilledParts(
                snapshot.AiTitle ?? false,
                snapshot.AiIngredients ?? false,
                snapshot.AiSteps ?? false
            ),
            AiModels = [.. snapshot.AiModels ?? []],
            Unsplit = snapshot.Unsplit ?? false,
            Duplicates =
            [
                .. (snapshot.Duplicates ?? []).Select(d => new ImportDuplicate(
                    d.RecipeId,
                    d.Title,
                    Enum.Parse<DuplicateReason>(d.Reason)
                )),
            ],
        };
    }

    private static ImportDraftLineSnapshot ToSnapshot(ImportDraftLine line)
    {
        if (line.Quantity is { Kind: not (QuantityKind.Exact or QuantityKind.Range) })
            throw new InvalidOperationException("Only exact amounts and ranges are stored.");

        return new(
            line.Text,
            line.Quantity?.Lo.Numerator.ToString(),
            line.Quantity?.Lo.Denominator.ToString(),
            line.Quantity?.Hi?.Numerator.ToString(),
            line.Quantity?.Hi?.Denominator.ToString(),
            line.Quantity?.Unit?.Code,
            line.Food,
            line.Note,
            line.Unsure,
            line.SuggestedByAi,
            line.Doubtful
        );
    }

    private static ImportDraftLine ToLine(ImportDraftLineSnapshot line)
    {
        Quantity? quantity = null;
        if (line.Numerator is not null && line.Denominator is not null)
        {
            var unit = line.Unit is null ? null : Unit.Find(line.Unit);
            var lo = new Rational(
                BigInteger.Parse(line.Numerator),
                BigInteger.Parse(line.Denominator)
            );
            quantity =
                line.NumeratorTo is not null && line.DenominatorTo is not null
                    ? Quantity.Range(
                        lo,
                        new Rational(
                            BigInteger.Parse(line.NumeratorTo),
                            BigInteger.Parse(line.DenominatorTo)
                        ),
                        unit
                    )
                    : Quantity.Exact(lo, unit);
        }
        return new(line.Text, quantity, line.Food, line.Note, line.Unsure)
        {
            SuggestedByAi = line.SuggestedByAi ?? false,
            Doubtful = line.Doubtful ?? false,
        };
    }
}
