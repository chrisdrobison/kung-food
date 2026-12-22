namespace KungFood.Kitchen;

/// <summary>Scaling a recipe to another pan: the exact factor is the area of your pan over the area of the recipe's.</summary>
public static class PanScale
{
    // Off by under one part in ten million, and a round pan against a round pan cancels it exactly.
    private static readonly Rational Pi = new(355, 113);

    private static readonly Rational CentimetresPerInch = new(254, 100);

    /// <summary>The area of your pan over the recipe's; null when either size is zero or less.</summary>
    public static Rational? CalculateFactor(Pan recipe, Pan yours)
    {
        if (recipe.Width.Sign <= 0 || recipe.Length.Sign <= 0)
        {
            return null;
        }
        if (yours.Width.Sign <= 0 || yours.Length.Sign <= 0)
        {
            return null;
        }
        return CalculateArea(yours) / CalculateArea(recipe);
    }

    private static Rational CalculateArea(Pan pan)
    {
        var across =
            pan.Shape == PanShape.Round ? Pi * pan.Width * pan.Width / 4 : pan.Width * pan.Length;
        var length = pan.Unit == PanUnit.Inch ? CentimetresPerInch : Rational.One;
        return across * length * length;
    }
}
