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
                                .Select(s => new Domain.Recipes.Step(s.Id, s.Text)),
                        ]
                    )),
            ],
            row.CreatedAt
        );

    public static Recipe ToRow(this Domain.Recipes.Recipe recipe, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            Id = recipe.Id,
            Title = recipe.Title,
            CreatedAt = recipe.CreatedAt,
            IngredientGroups =
            [
                .. recipe.IngredientGroups.Select(
                    (g, position) =>
                        new IngredientGroup
                        {
                            HouseholdId = householdId,
                            Id = g.Id,
                            RecipeId = recipe.Id,
                            Position = position,
                            Name = g.Name,
                            Lines =
                            [
                                .. g.Lines.Select(
                                    (l, linePosition) => l.ToRow(householdId, g.Id, linePosition)
                                ),
                            ],
                        }
                ),
            ],
            StepGroups =
            [
                .. recipe.StepGroups.Select(
                    (g, position) =>
                        new StepGroup
                        {
                            HouseholdId = householdId,
                            Id = g.Id,
                            RecipeId = recipe.Id,
                            Position = position,
                            Name = g.Name,
                            Steps =
                            [
                                .. g.Steps.Select(
                                    (s, stepPosition) =>
                                        new Step
                                        {
                                            HouseholdId = householdId,
                                            Id = s.Id,
                                            GroupId = g.Id,
                                            Position = stepPosition,
                                            Text = s.Text,
                                        }
                                ),
                            ],
                        }
                ),
            ],
        };

    private static Domain.Recipes.IngredientLine ToDomain(IngredientLine row) =>
        new(
            row.Id,
            row.Text,
            row is { QuantityNumerator: { } numerator, QuantityDenominator: { } denominator }
                ? QuantityOf(row, new Rational(numerator, denominator))
                : null,
            row.Food,
            row.Note
        );

    private static Quantity QuantityOf(IngredientLine row, Rational lo)
    {
        var unit = row.Unit is null ? null : Unit.Find(row.Unit);
        return row is { QuantityToNumerator: { } to, QuantityToDenominator: { } toDenominator }
            ? Quantity.Range(lo, new Rational(to, toDenominator), unit)
            : Quantity.Exact(lo, unit);
    }

    private static IngredientLine ToRow(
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
        };
    }
}
