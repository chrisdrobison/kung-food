using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>Scales a recipe's amounts with the Kitchen engine.</summary>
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
            FormatYield(recipe.Yield, factor),
            [
                .. recipe.IngredientGroups.Select(group => new ScaledIngredientGroup(
                    group.Name,
                    [.. group.Lines.Select(line => Scale(line, factor, units))]
                )),
            ]
        );

    /// <summary>Writes the line's words after its amount: the food and its note, or the original text when it has no food.</summary>
    internal static string FormatLabel(IngredientLine line) =>
        line.Food is null ? line.Text
        : line.Note is null ? line.Food
        : $"{line.Food}, {line.Note}";

    private static ScaledIngredientLine Scale(
        IngredientLine line,
        Rational factor,
        RecipeUnits units
    )
    {
        var label = FormatLabel(line);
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
    public static string? FormatYield(RecipeYield? yield, Rational factor) =>
        yield switch
        {
            null => null,
            { Amount: { } amount } => string.Join(
                ' ',
                new[]
                {
                    ServingsScale.FormatYield(
                        ServingsScale.ScaleYield(amount, yield.AmountTo, factor)
                    ),
                    yield.Unit,
                }.Where(part => !string.IsNullOrWhiteSpace(part))
            ),
            _ => yield.Unit,
        };
}
