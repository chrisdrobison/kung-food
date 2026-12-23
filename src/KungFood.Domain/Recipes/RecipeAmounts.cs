using System.Numerics;
using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>A recipe's amounts as the recipe page shows them: the C# counterpart of <c>describeShownIngredient</c> and <c>formatFactor</c> in the web app.</summary>
public static class RecipeAmounts
{
    private static readonly BigInteger PartLimit = BigInteger.Pow(10, 30);

    /// <summary>Whether the recipe page can show a recipe at the factor: above zero, with parts of at most 30 digits, as <c>isScale</c> in the web app.</summary>
    public static bool IsScale(Rational factor) =>
        factor.Sign > 0 && factor.Numerator < PartLimit && factor.Denominator < PartLimit;

    /// <summary>Works out every ingredient line at <paramref name="factor"/> in <paramref name="view"/>, by the line's scale mode.</summary>
    public static IReadOnlyList<ShownIngredientGroup> ShowIngredients(
        Recipe recipe,
        Rational factor,
        RecipeAmountView view
    ) =>
        [
            .. recipe.IngredientGroups.Select(group => new ShownIngredientGroup(
                group.Name,
                [.. group.Lines.Select(line => ShowLine(line, factor, view))]
            )),
        ];

    /// <summary>Writes the factor in words: "1½×", or what it is closest to with the exact fraction.</summary>
    public static string FormatFactor(Rational factor)
    {
        var shown = QuantityDisplay.Display(Quantity.Exact(factor), UnitSystem.Us);
        if (shown.Low!.IsExact)
            return $"{shown.Text}×";
        return factor.Numerator < 100 && factor.Denominator < 100
            ? $"about {shown.Text}× ({factor})"
            : $"about {shown.Text}×";
    }

    private static ShownIngredientLine ShowLine(
        IngredientLine line,
        Rational factor,
        RecipeAmountView view
    )
    {
        var label = RecipeScaling.FormatLabel(line);
        // The recipe page shows an amount only for a line with both a quantity and a food.
        if (line.Quantity is not { } quantity || line.Food is null)
            return new ShownIngredientLine(line.Id, "", label, false, IngredientRemark.None);

        var mode = LineScaleModeResolver.ResolveScaleMode(
            line.KnownFood?.ScaleMode ?? ScaleMode.Linear,
            line.Note
        );
        var remark =
            ScaleModeDisplay.ShouldTasteAndAdjust(quantity, factor, mode)
                ? IngredientRemark.TasteAndAdjust
            : ScaleModeDisplay.IsNotScaled(quantity, factor, mode) ? IngredientRemark.NotScaled
            : IngredientRemark.None;
        var system = view is RecipeAmountView.Us or RecipeAmountView.Ounces
            ? UnitSystem.Us
            : UnitSystem.Metric;

        if (view is RecipeAmountView.Grams or RecipeAmountView.Ounces)
        {
            var weighed = WeightViewDisplay.Display(
                quantity,
                line.EstimatedWeight,
                factor,
                system,
                DisplayTolerance.Default,
                mode
            );
            return new ShownIngredientLine(
                line.Id,
                weighed.Text,
                label,
                weighed.IsEstimate,
                remark
            );
        }

        return new ShownIngredientLine(
            line.Id,
            ScaleModeDisplay.Display(quantity, factor, mode, system).Text,
            label,
            false,
            remark
        );
    }
}
