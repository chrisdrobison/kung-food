using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

/// <summary>Reads the exact numbers of the shared golden fixtures.</summary>
internal static class FixtureNumbers
{
    /// <summary>Parses a whole number written as text or as a JSON number.</summary>
    public static BigInteger ParseInteger(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );

    /// <summary>Parses a fraction written as `n` over `d`.</summary>
    public static Rational ParseFraction(JsonElement fraction) =>
        new(ParseInteger(fraction.GetProperty("n")), ParseInteger(fraction.GetProperty("d")));

    /// <summary>Parses a fraction that may be missing.</summary>
    public static Rational? ParseOptionalFraction(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? ParseFraction(value) : null;
}
