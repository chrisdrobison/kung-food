using System.Globalization;
using System.Numerics;
using KungFood.Kitchen;

namespace KungFood.Domain.Foods;

/// <summary>Exact conversion between a decimal such as <c>14.2</c> and a <see cref="Rational"/>, so a gram weight never passes through floating point.</summary>
public static class ExactDecimal
{
    /// <summary>The exact value of a plain decimal text (<c>125</c>, <c>14.2</c>); refuses anything else.</summary>
    public static Rational Parse(string text)
    {
        var point = text.IndexOf('.');
        var digits = point < 0 ? text : text.Remove(point, 1);
        var scale = point < 0 ? 0 : text.Length - point - 1;
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit) || text.Count(c => c == '.') > 1)
            throw new FormatException($"'{text}' is not a plain decimal.");
        return new Rational(
            BigInteger.Parse(digits, CultureInfo.InvariantCulture),
            BigInteger.Pow(10, scale)
        );
    }

    public static Rational FromDecimal(decimal value) =>
        Parse(value.ToString(CultureInfo.InvariantCulture));

    /// <summary>The same value as a decimal; refuses a value a decimal cannot hold exactly.</summary>
    public static decimal ToDecimal(Rational value)
    {
        var result = (decimal)value.Numerator / (decimal)value.Denominator;
        if (FromDecimal(result) != value)
            throw new InvalidOperationException($"{value} is not an exact decimal.");
        return result;
    }
}
