using System.Numerics;
using System.Text.RegularExpressions;

namespace KungFood.Kitchen;

/// <summary>Reads one free-text ingredient line into an exact quantity, unit, food and note. Never throws.</summary>
public static class IngredientLineParser
{
    public const int Version = 2;

    private static readonly Regex Whitespace = new(@"[\s﻿]+", RegexOptions.Compiled);
    private static readonly Regex SecondAmount = new(
        @"^[\p{L}. ]+/ ?\.?\p{N}",
        RegexOptions.Compiled
    );
    private static readonly Regex Substance = new(@"[\p{L}\p{N}]", RegexOptions.Compiled);

    private static readonly Dictionary<char, Rational> Glyphs = new()
    {
        ['½'] = new(1, 2),
        ['⅓'] = new(1, 3),
        ['⅔'] = new(2, 3),
        ['¼'] = new(1, 4),
        ['¾'] = new(3, 4),
        ['⅕'] = new(1, 5),
        ['⅖'] = new(2, 5),
        ['⅗'] = new(3, 5),
        ['⅘'] = new(4, 5),
        ['⅙'] = new(1, 6),
        ['⅚'] = new(5, 6),
        ['⅛'] = new(1, 8),
        ['⅜'] = new(3, 8),
        ['⅝'] = new(5, 8),
        ['⅞'] = new(7, 8),
    };

    private static readonly Dictionary<string, Unit> Aliases = BuildAliases();

    private static readonly HashSet<string> PackageWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "can",
        "cans",
        "jar",
        "jars",
        "package",
        "packages",
        "pkg",
        "pkgs",
        "bottle",
        "bottles",
        "box",
        "boxes",
        "bag",
        "bags",
        "carton",
        "cartons",
        "tin",
        "tins",
    };

    public static ParsedIngredientLine Parse(string text)
    {
        var line = Whitespace.Replace(text.Replace('⁄', '/'), " ").Trim();
        return ParseLine(line) is { } parsed
            ? new ParsedIngredientLine(text, parsed.Quantity, parsed.Food, parsed.Note)
            : new ParsedIngredientLine(text, null, null, null);
    }

    /// <summary>Cuts a line after the amount it opens with, keeping its own characters; the amount is null when there is nothing to cut, or when a slash and a second amount follow before a unit is read ("2 cups/500 ml milk").</summary>
    public static AmountSplit SplitAmount(string text)
    {
        var written = Whitespace.Replace(text, " ").Trim();
        if (
            ParseLine(written.Replace('⁄', '/'))
                is not { Quantity: { } quantity, AmountEnd: var end }
            || end >= written.Length
            || (quantity.Unit is null && written[end] != ' ')
        )
        {
            return new AmountSplit(null, written);
        }
        var rest = written[end..].TrimStart();
        if (rest[0] is '/' or '%' || (quantity.Unit is null && SecondAmount.IsMatch(rest)))
        {
            return new AmountSplit(null, written);
        }
        return new AmountSplit(written[..end], rest, written[end] == ' ');
    }

    /// <summary>The exact amount a text says on its own ("1 1/2", "½", "2.5"), or null when it is anything else, including a zero denominator.</summary>
    public static Rational? ParseAmount(string text)
    {
        var line = Whitespace.Replace(text.Replace('⁄', '/'), " ").Trim();
        return ReadNumber(line, 0) is { Valid: true } reading && reading.End == line.Length
            ? reading.Value
            : null;
    }

    /// <summary>The unit a name stands for, as the parser reads it ("cups", "tbsp", "fl oz"), or null when it is not one.</summary>
    public static Unit? FindUnit(string name)
    {
        var line = Whitespace.Replace(name, " ").Trim();
        return
            line.Length > 0
            && ReadUnit(line, 0) is { Unit: { } unit, End: var end }
            && end == line.Length
            ? unit
            : null;
    }

    private static (Quantity? Quantity, int AmountEnd, string Food, string? Note)? ParseLine(
        string line
    )
    {
        Quantity? quantity = null;
        Unit? unit = null;
        var end = 0;
        if (ReadNumber(line, 0) is { } first)
        {
            if (!first.Valid)
            {
                return null;
            }
            end = first.End;
            Reading? second = null;
            if (
                FindRangeSeparatorEnd(line, end) is { } afterSeparator
                && ReadNumber(line, afterSeparator) is { } high
            )
            {
                if (!high.Valid || high.Value < first.Value)
                {
                    return null;
                }
                second = high;
                end = high.End;
            }
            if (
                second is null
                && end + 1 < line.Length
                && line[end] == '-'
                && char.IsAsciiLetter(line[end + 1])
            )
            {
                end = 0;
            }
            else
            {
                (unit, end) = ReadUnit(line, end);
                quantity = second is { } to
                    ? Quantity.Range(first.Value, to.Value, unit)
                    : Quantity.Exact(first.Value, unit);
            }
        }

        var amountEnd = end;
        var rest = StripLeadingOf(line[end..].Trim());
        string? leadingNote = null;
        if (quantity is { Unit: null } && ReadPack(rest) is { } pack)
        {
            (leadingNote, rest) = pack;
        }
        else if (rest.StartsWith('('))
        {
            var close = rest.IndexOf(')');
            leadingNote = rest[1..(close < 0 ? rest.Length : close)].Trim();
            rest = close < 0 ? "" : rest[(close + 1)..].Trim();
            var word = ReadLeadingWord(rest);
            if (PackageWords.Contains(word))
            {
                leadingNote = leadingNote.Length == 0 ? word : $"{leadingNote} {word}";
                rest = StripLeadingOf(rest[word.Length..].Trim());
            }
        }

        var (food, trailingNote) = SplitFoodAndNote(rest);
        if (food.EndsWith(" to taste", StringComparison.OrdinalIgnoreCase))
        {
            trailingNote = JoinNotes(food[^8..], trailingNote);
            food = food[..^9].Trim();
        }
        if (!Substance.IsMatch(food) || food[0] is '-' or '–' or '—')
        {
            return null;
        }
        return (quantity, amountEnd, food, JoinNotes(leadingNote, trailingNote));
    }

    /// <summary>Reads a pack size after a count ("x 400g tins") as a note, never multiplied.</summary>
    private static (string Note, string Remainder)? ReadPack(string rest)
    {
        if (rest.Length < 3 || rest[0] is not ('x' or 'X' or '×'))
        {
            return null;
        }
        var start = rest[1] == ' ' ? 2 : 1;
        if (ReadNumber(rest, start) is not { Valid: true } size)
        {
            return null;
        }
        var (unit, end) = ReadUnit(rest, size.End);
        if (unit is null)
        {
            return null;
        }
        var note = rest[start..end];
        var after = rest[end..].Trim();
        var word = ReadLeadingWord(after);
        if (PackageWords.Contains(word))
        {
            note = $"{note} {word}";
            after = StripLeadingOf(after[word.Length..].Trim());
        }
        return (note, after);
    }

    private static (string Food, string? Note) SplitFoodAndNote(string text)
    {
        var at = text.AsSpan().IndexOfAny(',', '(');
        if (at < 0)
        {
            return (text, null);
        }
        var food = text[..at].Trim();
        if (text[at] == ',')
        {
            return (food, JoinNotes(text[(at + 1)..].Trim(), null));
        }
        var close = text.IndexOf(')', at);
        var inner = text[(at + 1)..(close < 0 ? text.Length : close)].Trim();
        var after = close < 0 ? "" : text[(close + 1)..].Trim().TrimStart(',').Trim();
        return (food, JoinNotes(inner, after));
    }

    private static string? JoinNotes(string? first, string? second) =>
        (first, second) switch
        {
            (null or "", null or "") => null,
            (null or "", _) => second,
            (_, null or "") => first,
            _ => $"{first}, {second}",
        };

    private static string StripLeadingOf(string text) =>
        text.StartsWith("of ", StringComparison.OrdinalIgnoreCase) ? text[3..].Trim() : text;

    private static string ReadLeadingWord(string text)
    {
        var length = 0;
        while (length < text.Length && char.IsAsciiLetter(text[length]))
        {
            length++;
        }
        return text[..length];
    }

    private static int? FindRangeSeparatorEnd(string line, int from)
    {
        var i = from;
        if (i < line.Length && line[i] == ' ')
        {
            i++;
        }
        if (i < line.Length && line[i] is '-' or '–' or '—')
        {
            i++;
            return i < line.Length && line[i] == ' ' ? i + 1 : i;
        }
        return
            i == from + 1
            && string.Compare(line, i, "to ", 0, 3, StringComparison.OrdinalIgnoreCase) == 0
            ? i + 3
            : null;
    }

    private static (Unit? Unit, int End) ReadUnit(string line, int from)
    {
        var start = from < line.Length && line[from] == ' ' ? from + 1 : from;
        var (token, end) = ReadToken(line, start);
        if (token.Length == 0)
        {
            return (null, from);
        }
        if (token.ToLowerInvariant() is "fl" or "fluid" && end < line.Length && line[end] == ' ')
        {
            var (next, nextEnd) = ReadToken(line, end + 1);
            if (next.ToLowerInvariant() is "oz" or "ounce" or "ounces")
            {
                return (Unit.FluidOunce, nextEnd);
            }
        }
        var key = token.Length == 1 ? token : token.ToLowerInvariant();
        return Aliases.TryGetValue(key, out var unit) ? (unit, end) : (null, from);
    }

    private static (string Token, int End) ReadToken(string line, int start)
    {
        var end = start;
        while (end < line.Length && char.IsAsciiLetter(line[end]))
        {
            end++;
        }
        var token = line[start..end];
        if (end < line.Length && line[end] == '.')
        {
            end++;
        }
        return end == line.Length || line[end] is ' ' or ',' or '(' ? (token, end) : ("", start);
    }

    private readonly record struct Reading(Rational Value, int End, bool Valid = true);

    private static Reading? ReadNumber(string s, int start)
    {
        var whole = ReadDigits(s, start);
        var i = start + whole.Length;
        if (whole.Length == 0)
        {
            if (i < s.Length && Glyphs.TryGetValue(s[i], out var glyph))
            {
                return ReadIfTerminated(s, glyph, i + 1);
            }
            return ReadDecimalPoint(s, i) is { } point
                ? ReadIfTerminated(s, FromDecimal("", point.Fraction), point.End)
                : null;
        }

        var w = BigInteger.Parse(whole);
        if (i < s.Length && s[i] == '-')
        {
            if (i + 1 < s.Length && Glyphs.TryGetValue(s[i + 1], out var hyphenGlyph))
            {
                if (ReadIfTerminated(s, new Rational(w) + hyphenGlyph, i + 2) is { } hyphenated)
                {
                    return hyphenated;
                }
            }
            else if (
                ReadFraction(s, i + 1) is { Valid: true } part
                && part.Value < Rational.One
                && ReadIfTerminated(s, new Rational(w) + part.Value, part.End)
                    is { } hyphenatedFraction
            )
            {
                return hyphenatedFraction;
            }
        }
        var glyphAt = i < s.Length && s[i] == ' ' ? i + 1 : i;
        if (glyphAt < s.Length && Glyphs.TryGetValue(s[glyphAt], out var mixedGlyph))
        {
            if (ReadIfTerminated(s, new Rational(w) + mixedGlyph, glyphAt + 1) is { } mixed)
            {
                return mixed;
            }
        }
        if (i < s.Length && s[i] == ' ' && ReadFraction(s, i + 1) is { } mixedFraction)
        {
            return mixedFraction.Valid
                ? ReadIfTerminated(s, new Rational(w) + mixedFraction.Value, mixedFraction.End)
                : mixedFraction;
        }
        if (i < s.Length && s[i] == '/' && ReadFraction(s, start) is { } simple)
        {
            return simple.Valid ? ReadIfTerminated(s, simple.Value, simple.End) : simple;
        }
        if (
            ReadDecimalPoint(s, i) is { } fraction
            && ReadIfTerminated(s, FromDecimal(whole, fraction.Fraction), fraction.End)
                is { } number
        )
        {
            return number;
        }
        return ReadIfTerminated(s, new Rational(w), i);
    }

    private static Reading? ReadIfTerminated(string s, Rational value, int end) =>
        end < s.Length && (char.IsAsciiDigit(s[end]) || s[end] == '/')
            ? null
            : new Reading(value, end);

    private static Reading? ReadFraction(string s, int start)
    {
        var numerator = ReadDigits(s, start);
        var slash = start + numerator.Length;
        if (numerator.Length == 0 || slash >= s.Length || s[slash] != '/')
        {
            return null;
        }
        var denominator = ReadDigits(s, slash + 1);
        if (denominator.Length == 0)
        {
            return null;
        }
        var d = BigInteger.Parse(denominator);
        var end = slash + 1 + denominator.Length;
        return d.IsZero
            ? new Reading(Rational.Zero, end, Valid: false)
            : new Reading(new Rational(BigInteger.Parse(numerator), d), end);
    }

    private static (string Fraction, int End)? ReadDecimalPoint(string s, int at)
    {
        if (at >= s.Length || s[at] != '.')
        {
            return null;
        }
        var digits = ReadDigits(s, at + 1);
        return digits.Length == 0 ? null : (digits, at + 1 + digits.Length);
    }

    private static Rational FromDecimal(string whole, string fraction) =>
        new(BigInteger.Parse("0" + whole + fraction), BigInteger.Pow(10, fraction.Length));

    private static string ReadDigits(string s, int start)
    {
        var end = start;
        while (end < s.Length && char.IsAsciiDigit(s[end]))
        {
            end++;
        }
        return s[start..end];
    }

    private static Dictionary<string, Unit> BuildAliases()
    {
        var table = new Dictionary<string, Unit>(StringComparer.Ordinal);
        void Add(Unit unit, params string[] names)
        {
            foreach (var name in names)
            {
                table[name] = unit;
            }
        }
        Add(Unit.Cup, "cup", "cups", "c", "C");
        Add(Unit.Tablespoon, "tbsp", "tbsps", "tablespoon", "tablespoons", "tbs", "tbl", "T");
        Add(Unit.Teaspoon, "tsp", "tsps", "teaspoon", "teaspoons", "t");
        Add(Unit.FluidOunce, "floz");
        Add(Unit.Pint, "pt", "pint", "pints");
        Add(Unit.Quart, "qt", "quart", "quarts");
        Add(Unit.Gallon, "gal", "gallon", "gallons");
        Add(Unit.Milliliter, "ml", "milliliter", "milliliters", "millilitre", "millilitres");
        Add(Unit.Liter, "l", "L", "liter", "liters", "litre", "litres");
        Add(Unit.Gram, "g", "gm", "gram", "grams");
        Add(Unit.Kilogram, "kg", "kilogram", "kilograms");
        Add(Unit.Ounce, "oz", "ounce", "ounces");
        Add(Unit.Pound, "lb", "lbs", "pound", "pounds");
        return table;
    }
}
