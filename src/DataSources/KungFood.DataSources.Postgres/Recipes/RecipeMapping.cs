using System.Numerics;
using KungFood.Kitchen;

namespace KungFood.DataSources.Postgres.Recipes;

internal static class RecipeMapping
{
    public static Domain.Recipes.Recipe ToDomain(this Recipe row) =>
        new(
            row.Id,
            row.Title,
            [
                .. row
                    .IngredientGroups.OrderBy(g => g.Position)
                    .Select(g => new Domain.Recipes.IngredientGroup(
                        g.Id,
                        g.Name,
                        [.. g.Lines.OrderBy(l => l.Position).Select(ToDomain)]
                    )),
            ],
            [
                .. row
                    .StepGroups.OrderBy(g => g.Position)
                    .Select(g => new Domain.Recipes.StepGroup(
                        g.Id,
                        g.Name,
                        [
                            .. g
                                .Steps.OrderBy(s => s.Position)
                                .Select(s => new Domain.Recipes.Step(
                                    s.Id,
                                    s.Text,
                                    [
                                        .. s
                                            .Links.OrderBy(l => l.Start)
                                            .Select(l => new Domain.Recipes.IngredientLink(
                                                l.LineId,
                                                l.Start,
                                                l.Length
                                            )),
                                    ]
                                )),
                        ]
                    )),
            ],
            row.CreatedAt,
            row.UpdatedAt,
            row.Version,
            row.ProvenanceMethod is not null
                ? new Domain.Recipes.RecipeProvenance(
                    row.ProvenanceSourceUrl is { } sourceUrl ? new Uri(sourceUrl) : null,
                    row.ProvenanceMethod!.Value,
                    row.ProvenanceImportId,
                    row.ProvenanceImportedAt!.Value,
                    row.ProvenanceParserVersion!.Value,
                    row.ProvenanceAiModel,
                    row.ProvenanceFileName,
                    row.ProvenanceAssistantTokenName,
                    row.ProvenanceAssistantTokenId,
                    row.ProvenanceDriveFileId
                )
                : null
        )
        {
            Yield = row.ToYield(),
            PrepMinutes = row.PrepMinutes,
            CookMinutes = row.CookMinutes,
            TotalMinutes = row.TotalMinutes,
            Notes = [.. row.Notes],
            Tags = [.. row.Tags],
            CopiedFrom = row.CopiedFromRecipeId is not null
                ? new Domain.Recipes.CopiedFrom(
                    row.CopiedFromHouseholdName!,
                    row.CopiedFromCookbookId!.Value,
                    row.CopiedFromRecipeId.Value,
                    row.CopiedFromVersion!.Value,
                    row.CopiedFromCopiedAt!.Value
                )
                : null,
        };

    public static Domain.Recipes.RecipeYield? ToYield(this Recipe row) =>
        ToYield(
            row.YieldNumerator,
            row.YieldDenominator,
            row.YieldNumeratorTo,
            row.YieldDenominatorTo,
            row.YieldUnit
        );

    /// <summary>The yield the stored columns hold; null when there is neither an amount nor a unit.</summary>
    public static Domain.Recipes.RecipeYield? ToYield(
        BigInteger? numerator,
        BigInteger? denominator,
        BigInteger? numeratorTo,
        BigInteger? denominatorTo,
        string? unit
    ) =>
        numerator is not null || unit is not null
            ? new Domain.Recipes.RecipeYield(
                ToRational(numerator, denominator),
                ToRational(numeratorTo, denominatorTo),
                unit
            )
            : null;

    private static Rational? ToRational(BigInteger? numerator, BigInteger? denominator) =>
        numerator is { } n && denominator is { } d ? new Rational(n, d) : null;

    public static Recipe ToRow(this Domain.Recipes.Recipe recipe, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = recipe.Id,
            Title = recipe.Title,
            CreatedAt = recipe.CreatedAt,
            UpdatedAt = recipe.UpdatedAt,
            Version = recipe.Version,
            ProvenanceSourceUrl = recipe.Provenance?.SourceUrl?.AbsoluteUri,
            ProvenanceMethod = recipe.Provenance?.Method,
            ProvenanceImportId = recipe.Provenance?.ImportId,
            ProvenanceImportedAt = recipe.Provenance?.ImportedAt,
            ProvenanceParserVersion = recipe.Provenance?.ParserVersion,
            ProvenanceAiModel = recipe.Provenance?.AiModel,
            ProvenanceFileName = recipe.Provenance?.FileName,
            ProvenanceAssistantTokenName = recipe.Provenance?.AssistantTokenName,
            ProvenanceAssistantTokenId = recipe.Provenance?.AssistantTokenId,
            ProvenanceDriveFileId = recipe.Provenance?.DriveFileId,
            CopiedFromHouseholdName = recipe.CopiedFrom?.HouseholdName,
            CopiedFromCookbookId = recipe.CopiedFrom?.CookbookId,
            CopiedFromRecipeId = recipe.CopiedFrom?.RecipeId,
            CopiedFromVersion = recipe.CopiedFrom?.Version,
            CopiedFromCopiedAt = recipe.CopiedFrom?.CopiedAt,
            YieldNumerator = recipe.Yield?.Amount?.Numerator,
            YieldDenominator = recipe.Yield?.Amount?.Denominator,
            YieldNumeratorTo = recipe.Yield?.AmountTo?.Numerator,
            YieldDenominatorTo = recipe.Yield?.AmountTo?.Denominator,
            YieldUnit = recipe.Yield?.Unit,
            PrepMinutes = recipe.PrepMinutes,
            CookMinutes = recipe.CookMinutes,
            TotalMinutes = recipe.TotalMinutes,
            Notes = [.. recipe.Notes],
            Tags = [.. recipe.Tags],
            TagKeys = [.. Domain.Recipes.RecipeTags.ToKeys(recipe.Tags)],
            IngredientGroups =
            [
                .. recipe.IngredientGroups.Select(
                    (g, position) =>
                    {
                        var row = g.ToRow(householdId, recipe.Id, position);
                        row.Lines =
                        [
                            .. g.Lines.Select(
                                (l, linePosition) => l.ToRow(householdId, g.Id, linePosition)
                            ),
                        ];
                        return row;
                    }
                ),
            ],
            StepGroups =
            [
                .. recipe.StepGroups.Select(
                    (g, position) =>
                    {
                        var row = g.ToRow(householdId, recipe.Id, position);
                        row.Steps =
                        [
                            .. g.Steps.Select(
                                (s, stepPosition) => s.ToRow(householdId, g.Id, stepPosition)
                            ),
                        ];
                        return row;
                    }
                ),
            ],
        };

    public static IngredientGroup ToRow(
        this Domain.Recipes.IngredientGroup group,
        Guid householdId,
        Guid recipeId,
        int position
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = group.Id,
            RecipeId = recipeId,
            Position = position,
            Name = group.Name,
        };

    public static StepGroup ToRow(
        this Domain.Recipes.StepGroup group,
        Guid householdId,
        Guid recipeId,
        int position
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = group.Id,
            RecipeId = recipeId,
            Position = position,
            Name = group.Name,
        };

    public static Step ToRow(
        this Domain.Recipes.Step step,
        Guid householdId,
        Guid groupId,
        int position
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = step.Id,
            GroupId = groupId,
            Position = position,
            Text = step.Text,
            Links =
            [
                .. step.Links.Select(l => new StepIngredientLink
                {
                    HouseholdId = householdId,
                    StepId = step.Id,
                    Start = l.Start,
                    Length = l.Length,
                    LineId = l.LineId,
                }),
            ],
        };

    private static Domain.Recipes.IngredientLine ToDomain(IngredientLine row) =>
        new(
            row.Id,
            row.Text,
            row is { QuantityNumerator: { } numerator, QuantityDenominator: { } denominator }
                ? ToQuantity(row, new Rational(numerator, denominator))
                : null,
            row.Food,
            row.Note
        )
        {
            SubRecipeId = row.SubRecipeId,
        };

    private static Quantity ToQuantity(IngredientLine row, Rational lo)
    {
        var unit = row.Unit is null ? null : Unit.Find(row.Unit);
        return row is { QuantityToNumerator: { } to, QuantityToDenominator: { } toDenominator }
            ? Quantity.Range(lo, new Rational(to, toDenominator), unit)
            : Quantity.Exact(lo, unit);
    }

    public static IngredientLine ToRow(
        this Domain.Recipes.IngredientLine line,
        Guid householdId,
        Guid groupId,
        int position
    )
    {
        if (line.Quantity is { Kind: not (QuantityKind.Exact or QuantityKind.Range) })
            throw new InvalidOperationException("Only exact amounts and ranges are stored.");

        return new()
        {
            HouseholdId = householdId,
            Id = line.Id,
            GroupId = groupId,
            Position = position,
            Text = line.Text,
            QuantityNumerator = line.Quantity?.Lo.Numerator,
            QuantityDenominator = line.Quantity?.Lo.Denominator,
            QuantityToNumerator = line.Quantity?.Hi?.Numerator,
            QuantityToDenominator = line.Quantity?.Hi?.Denominator,
            Unit = line.Quantity?.Unit?.Code,
            Food = line.Food,
            Note = line.Note,
            SubRecipeId = line.SubRecipeId,
        };
    }
}
