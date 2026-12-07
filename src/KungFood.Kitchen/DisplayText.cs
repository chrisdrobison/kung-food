using System.Numerics;

namespace KungFood.Kitchen;

internal static class DisplayText
{
    public static string Render(DisplayedQuantity displayed)
    {
        if (displayed.Kind == QuantityKind.ToTaste || displayed.Low is null)
        {
            return "to taste";
        }
        var text = displayed.High is null
            ? Render(displayed.Low)
            : $"{RenderLowEnd(displayed.Low, displayed.High)} to {Render(displayed.High)}";
        return displayed.Kind == QuantityKind.Approximate ? $"about {text}" : text;
    }

    private static string Render(DisplayAmount amount) =>
        amount.Form == DisplayForm.Pinch ? "a pinch" : string.Join(" + ", amount.Terms.Select(Render));

    private static string RenderLowEnd(DisplayAmount low, DisplayAmount high) =>
        low is { Form: DisplayForm.Measure, Terms: [var only] }
        && high is { Form: DisplayForm.Measure, Terms: [var other] }
        && only.Unit == other.Unit
            ? Fraction(only.Amount)
            : Render(low);

    private static string Render(DisplayTerm term) => $"{Fraction(term.Amount)} {UnitName(term)}";

    private static string UnitName(DisplayTerm term) =>
        term.Unit == Unit.Cup && term.Amount > Rational.One ? "cups" : term.Unit.Code;

    private static string Fraction(Rational amount)
    {
        var whole = BigInteger.Divide(amount.Numerator, amount.Denominator);
        var remainder = amount - new Rational(whole);
        if (remainder.Sign == 0)
        {
            return whole.ToString();
        }
        var key = (int)remainder.Numerator * 100 + (int)remainder.Denominator;
        var glyph = key switch
        {
            102 => "½",
            103 => "⅓",
            203 => "⅔",
            104 => "¼",
            304 => "¾",
            108 => "⅛",
            308 => "⅜",
            508 => "⅝",
            708 => "⅞",
            _ => throw new InvalidOperationException($"No fraction glyph for {remainder}."),
        };
        return whole.IsZero ? glyph : whole + glyph;
    }
}
