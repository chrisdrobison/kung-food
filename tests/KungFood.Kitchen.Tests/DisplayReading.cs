using System.Globalization;
using System.Numerics;

namespace KungFood.Kitchen.Tests;

/// <summary>Reads displays and their text back, independently of the engine's own rendering code.</summary>
internal static class DisplayReading
{
    private static readonly Dictionary<string, Rational> Glyphs = new()
    {
        ["½"] = new(1, 2),
        ["⅓"] = new(1, 3),
        ["⅔"] = new(2, 3),
        ["¼"] = new(1, 4),
        ["¾"] = new(3, 4),
        ["⅛"] = new(1, 8),
        ["⅜"] = new(3, 8),
        ["⅝"] = new(5, 8),
        ["⅞"] = new(7, 8),
    };

    public static Unit GetViewUnit(Dimension dimension, UnitSystem view) =>
        (dimension, view) switch
        {
            (Dimension.Volume, UnitSystem.Us) => Unit.Teaspoon,
            (Dimension.Volume, _) => Unit.Milliliter,
            (_, UnitSystem.Us) => Unit.Ounce,
            _ => Unit.Gram,
        };

    /// <summary>The amount in the view's base unit (tsp, mL, oz, g) or as a plain number for counts.</summary>
    public static Rational ConvertToBaseAmount(
        Rational amount,
        Quantity quantity,
        UnitSystem view
    ) =>
        quantity.Unit is null
            ? amount
            : amount * quantity.Unit.ToBase / GetViewUnit(quantity.Dimension, view).ToBase;

    /// <summary>What the display adds up to in the view's base unit; a pinch counts as nothing.</summary>
    public static Rational SumDisplayValue(DisplayAmount amount, Quantity quantity, UnitSystem view)
    {
        var baseUnit = quantity.Unit is null ? null : GetViewUnit(quantity.Dimension, view);
        return amount.Terms.Aggregate(Rational.Zero, (sum, t) =>
            sum + t.Amount * (t.Unit is null ? Rational.One : t.Unit.ToBase / baseUnit!.ToBase)
        );
    }

    public static IEnumerable<(Rational Exact, DisplayAmount Shown)> ListEnds(
        Quantity scaled,
        DisplayedQuantity shown,
        UnitSystem view
    )
    {
        yield return (ConvertToBaseAmount(scaled.Lo, scaled, view), shown.Low!);
        if (scaled.Hi is { } hi)
        {
            yield return (ConvertToBaseAmount(hi, scaled, view), shown.High!);
        }
    }

    public static Rational GetAbsoluteValue(Rational value) =>
        value.Sign < 0 ? Rational.Zero - value : value;

    public static string? IsZero(DisplayAmount shown, Unit? unit) =>
        shown
            is {
                Form: DisplayForm.Measure,
                IsExact: true,
                Terms: [{ Amount.Sign: 0, Unit: var u }]
            }
        && u == unit
            ? null
            : $"zero shows as a single exact 0 {unit?.Code}";

    public static DisplayedQuantity CreateSingleDisplay(QuantityKind kind, DisplayAmount amount) =>
        new(kind, amount, null);

    public static string DescribeTerms(DisplayAmount amount) =>
        amount.Form == DisplayForm.Pinch
            ? "a pinch"
            : string.Join(" + ", amount.Terms.Select(t => $"{t.Amount} {t.Unit?.Code}".Trim()));

    /// <summary>Null when the text is exactly a rendering of the structured result; otherwise what differs.</summary>
    public static string? TextDisagreement(DisplayedQuantity shown)
    {
        try
        {
            return FindDisagreement(shown);
        }
        catch (FormatException e)
        {
            return e.Message;
        }
    }

    private static string? FindDisagreement(DisplayedQuantity shown)
    {
        var text = shown.Text;
        if (shown.Kind == QuantityKind.ToTaste)
        {
            return text == "to taste" && shown.Low is null && shown.High is null
                ? null
                : $"to-taste text '{text}'";
        }
        if (shown.Kind == QuantityKind.Approximate)
        {
            if (!text.StartsWith("about ", StringComparison.Ordinal))
            {
                return $"approximate text '{text}' lacks 'about'";
            }
            text = text["about ".Length..];
        }
        else if (text.StartsWith("about ", StringComparison.Ordinal))
        {
            return $"text '{text}' says 'about' for a {shown.Kind}";
        }
        if (shown.High is null)
        {
            return Compare(shown.Low!, ReadAmount(text, null), text);
        }
        var parts = text.Split(" to ");
        if (parts.Length != 2)
        {
            return $"range text '{text}' is not 'low to high'";
        }
        var high = ReadAmount(parts[1], null);
        var sharedUnit = high is [{ } lastTerm] ? lastTerm : null;
        var low = ReadAmount(parts[0], sharedUnit);
        return Compare(shown.Low!, low, parts[0]) ?? Compare(shown.High, high, parts[1]);
    }

    private static string? Compare(DisplayAmount expected, List<DisplayTerm> read, string text)
    {
        if (expected.Form == DisplayForm.Pinch)
        {
            return text == "a pinch" && expected.Terms.Count == 0
                ? null
                : $"pinch shown as '{text}'";
        }
        var same =
            expected.Terms.Count == read.Count
            && expected
                .Terms.Zip(read)
                .All(p => p.First.Amount == p.Second.Amount && p.First.Unit == p.Second.Unit);
        return same
            ? null
            : $"'{text}' reads as {string.Join(" + ", read.Select(t => $"{t.Amount} {t.Unit?.Code}"))} but the terms are {DescribeTerms(expected)}";
    }

    private static List<DisplayTerm> ReadAmount(string text, DisplayTerm? sharedUnitFrom) =>
        text == "a pinch"
            ? []
            : [.. text.Split(" + ").Select(part => ReadTerm(part, sharedUnitFrom))];

    private static DisplayTerm ReadTerm(string part, DisplayTerm? sharedUnitFrom)
    {
        var tokens = part.Split(' ');
        var amount = ReadNumber(tokens[0]);
        if (tokens.Length == 1)
        {
            return new DisplayTerm(amount, sharedUnitFrom?.Unit);
        }
        var name = tokens[1];
        if (
            (name == "cups")
            != (name.StartsWith("cup", StringComparison.Ordinal) && amount > Rational.One)
        )
        {
            throw new FormatException($"'{part}' uses the wrong singular or plural of cup.");
        }
        var unit = name switch
        {
            "cups" => Unit.Cup,
            "mL" => Unit.Milliliter,
            "L" => Unit.Liter,
            _ => Unit.Find(name)
                ?? throw new FormatException($"Unknown unit '{name}' in '{part}'."),
        };
        return new DisplayTerm(amount, unit);
    }

    private static Rational ReadNumber(string token)
    {
        if (token.Contains('.'))
        {
            var halves = token.Split('.');
            return new Rational(
                BigInteger.Parse(halves[0] + halves[1], CultureInfo.InvariantCulture),
                BigInteger.Pow(10, halves[1].Length)
            );
        }
        var glyphStart = token.IndexOfAny(['½', '⅓', '⅔', '¼', '¾', '⅛', '⅜', '⅝', '⅞']);
        var whole =
            glyphStart == 0
                ? Rational.Zero
                : new Rational(
                    BigInteger.Parse(
                        glyphStart < 0 ? token : token[..glyphStart],
                        CultureInfo.InvariantCulture
                    )
                );
        return glyphStart < 0 ? whole : whole + Glyphs[token[glyphStart..]];
    }

    internal static readonly Rational[] OwnedTeaspoons =
    [
        new(1, 8),
        new(1, 4),
        new(1, 2),
        new(3, 4),
        1,
        new(3, 2),
        2,
        new(5, 2),
    ];
    internal static readonly Rational[] OwnedTablespoons = [1, new(3, 2), 2, 3];
    internal static readonly Rational[] CompoundTablespoons = [new(1, 2), 1, new(3, 2), 2, 3];
    internal static readonly Rational[] CompoundLeadTablespoons = [1, 2, 3];
    internal static readonly Rational[] CompoundTeaspoons =
    [
        new(1, 8),
        new(1, 4),
        new(1, 2),
        new(3, 4),
        1,
        new(3, 2),
        2,
    ];

    public static bool IsOwnedUsVolumeMeasure(IReadOnlyList<DisplayTerm> terms)
    {
        static bool IsInSet(Rational[] set, Rational amount) => set.Contains(amount);
        static bool IsCupFraction(Rational amount) =>
            amount >= new Rational(1, 4)
            && ((amount * 4).Denominator.IsOne || (amount * 3).Denominator.IsOne);

        return terms switch
        {
            [{ Unit: var u, Amount: var a }] when u == Unit.Teaspoon => IsInSet(OwnedTeaspoons, a),
            [{ Unit: var u, Amount: var a }] when u == Unit.Tablespoon => IsInSet(
                OwnedTablespoons,
                a
            ),
            [{ Unit: var u, Amount: var a }] when u == Unit.Cup => IsCupFraction(a),
            [{ Unit: var u1, Amount: var a1 }, { Unit: var u2, Amount: var a2 }]
                when u1 == Unit.Cup && u2 == Unit.Tablespoon => IsCupFraction(a1)
                && IsInSet(CompoundTablespoons, a2),
            [{ Unit: var u1, Amount: var a1 }, { Unit: var u2, Amount: var a2 }]
                when u1 == Unit.Tablespoon && u2 == Unit.Teaspoon => IsInSet(
                CompoundLeadTablespoons,
                a1
            ) && IsInSet(CompoundTeaspoons, a2),
            _ => false,
        };
    }
}
