using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Pantry;

/// <summary>
/// A product barcode: an EAN-8, or an EAN-13 (a UPC-A is its 12 digits with a leading 0), whose GS1 check digit holds.
/// </summary>
public sealed record Barcode
{
    private Barcode(string digits) => Digits = digits;

    /// <summary>8 digits for an EAN-8, 13 for anything else.</summary>
    public string Digits { get; }

    public static bool TryParse(string? text, [NotNullWhen(true)] out Barcode? barcode)
    {
        barcode = null;
        var trimmed = text?.Trim();
        if (
            trimmed is not { Length: 8 or 12 or 13 }
            || !trimmed.All(c => c is >= '0' and <= '9')
            || !CheckDigitHolds(trimmed)
        )
            return false;

        barcode = new Barcode(trimmed.Length == 12 ? "0" + trimmed : trimmed);
        return true;
    }

    public override string ToString() => Digits;

    private static bool CheckDigitHolds(string digits)
    {
        var sum = 0;
        for (var i = 0; i < digits.Length - 1; i++)
        {
            var fromRight = digits.Length - 1 - i;
            sum += (digits[i] - '0') * (fromRight % 2 == 1 ? 3 : 1);
        }
        return (10 - sum % 10) % 10 == digits[^1] - '0';
    }
}
