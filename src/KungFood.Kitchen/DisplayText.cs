using System.Numerics;

namespace KungFood.Kitchen;

internal static class DisplayText
{
    public static string Render(DisplayedQuantity displayed, CountNames? names)
    {
        if (displayed.Kind == QuantityKind.ToTaste || displayed.Low is null)
        {
            return "to taste";
        }
        var text = displayed.High is null
            ? Render(displayed.Low)
            : $"{RenderLowEnd(displayed.Low, displayed.High)} to {Render(displayed.High)}";
        if (names is not null && IsCount(displayed.Low))
        {
            var last = (displayed.High ?? displayed.Low).Terms[0].Amount;
            text =
                $"{text} {(last.Sign > 0 && last <= Rational.One ? names.Singular : names.Plural)}";
        }
        return displayed.Kind == QuantityKind.Approximate ? $"about {text}" : text;
    }

    private static bool IsCount(DisplayAmount amount) => amount.Terms is [{ Unit: null }];

    private static string Render(DisplayAmount amount) =>
        amount.Form == DisplayForm.Pinch
            ? "a pinch"
            : string.Join(" + ", amount.Terms.Select(Render));

    private static string RenderLowEnd(DisplayAmount low, DisplayAmount high) =>
        low is { Form: DisplayForm.Measure, Terms: [var only] }
        && high is { Form: DisplayForm.Measure, Terms: [var other] }
        && only.Unit == other.Unit
            ? FormatAmount(only)
            : Render(low);

    private static string Render(DisplayTerm term) =>
        term.Unit is null ? FormatAmount(term) : $"{FormatAmount(term)} {FormatUnitName(term)}";

    private static string FormatUnitName(DisplayTerm term) =>
        term.Unit switch
        {
            { Code: "cup" } when term.Amount > Rational.One => "cups",
            { Code: "ml" } => "mL",
            { Code: "l" } => "L",
            var unit => unit!.Code,
        };

    private static string FormatAmount(DisplayTerm term) =>
        term.Unit == Unit.Liter || term.Unit == Unit.Kilogram
            ? FormatDecimal(term.Amount)
            : FormatFraction(term.Amount);

    private static string FormatDecimal(Rational amount)
    {
        var whole = RationalRounding.Floor(amount);
        var thousandths = (amount - new Rational(whole)) * 1000;
        if (!thousandths.Denominator.IsOne)
        {
            throw new InvalidOperationException($"{amount} has more than three decimals.");
        }
        var digits = thousandths.Numerator.ToString().PadLeft(3, '0').TrimEnd('0');
        return digits.Length == 0 ? whole.ToString() : $"{whole}.{digits}";
    }

    private static string FormatFraction(Rational amount)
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
