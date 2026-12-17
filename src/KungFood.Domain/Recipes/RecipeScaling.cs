using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>Works a recipe out at a scale. Every amount is the Kitchen engine's; nothing here does arithmetic of its own.</summary>
public static class RecipeScaling
{
    public const int PartMax = 1_000_000;

    /// <summary>Whether the factor is above zero with a numerator and a denominator of at most a million.</summary>
    public static bool IsAllowed(Rational factor) =>
        factor.Sign > 0 && factor.Numerator <= PartMax && factor.Denominator <= PartMax;

    public static ScaledRecipe Scale(Recipe recipe, Rational factor, RecipeUnits units) =>
        new(
            recipe,
            factor,
            units,
            YieldText(recipe.Yield, factor),
            [
                .. recipe.IngredientGroups.Select(group => new ScaledIngredientGroup(
                    group.Name,
                    [.. group.Lines.Select(line => Scale(line, factor, units))]
                )),
            ]
        );

    private static ScaledIngredientLine Scale(
        IngredientLine line,
        Rational factor,
        RecipeUnits units
    )
    {
        var label =
            line.Food is null ? line.Text
            : line.Note is null ? line.Food
            : $"{line.Food}, {line.Note}";
        if (line.Quantity is not { } quantity)
            return new ScaledIngredientLine(line.Id, "", label, false, line.Text);

        if (units == RecipeUnits.Weight)
        {
            var shown = WeightViewDisplay.Display(quantity, line.EstimatedWeight, factor);
            return new ScaledIngredientLine(
                line.Id,
                shown.Text,
                label,
                shown.IsEstimate,
                line.Text
            );
        }

        var system = units == RecipeUnits.Metric ? UnitSystem.Metric : UnitSystem.Us;
        return new ScaledIngredientLine(
            line.Id,
            QuantityDisplay.Display(quantity.Scale(factor), system).Text,
            label,
            false,
            line.Text
        );
    }

    /// <summary>The yield as shown at the factor, as scaling shows it; a factor of one is the recipe's own.</summary>
    public static string? YieldText(RecipeYield? yield, Rational factor) =>
        yield switch
        {
            null => null,
            { Amount: { } amount } => string.Join(
                ' ',
                new[]
                {
                    ServingsScale.Text(ServingsScale.Scale(amount, yield.AmountTo, factor)),
                    yield.Unit,
                }.Where(part => !string.IsNullOrWhiteSpace(part))
            ),
            _ => yield.Unit,
        };
}
