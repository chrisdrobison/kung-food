using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class DisplayFixtures
{
    public static IReadOnlyList<DisplayFixtureRow> Rows { get; } = Load();

    public static string Describe(DisplayedQuantity displayed) =>
        Describe(
            displayed.Kind.ToString(),
            displayed.Low is null ? null : Describe(displayed.Low),
            displayed.High is null ? null : Describe(displayed.High)
        );

    private static string Describe(DisplayAmount amount) =>
        $"{amount.Form}/{(amount.IsExact ? "exact" : "rounded")}/"
        + string.Join(" + ", amount.Terms.Select(t => Describe(t.Amount, t.Unit?.Code)));

    private static string Describe(Rational amount, string? unit) =>
        unit is null ? $"{amount}" : $"{amount} {unit}";

    private static string Describe(string kind, string? low, string? high) =>
        $"{kind} low=[{low}] high=[{high}]";

    private static List<DisplayFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures");
        var rows = new List<DisplayFixtureRow>();
        foreach (
            var path in Directory
                .GetFiles(directory, "*.json")
                .OrderBy(p => p, StringComparer.Ordinal)
        )
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
            {
                rows.Add(Parse(row));
            }
        }
        return rows;
    }

    private static DisplayFixtureRow Parse(JsonElement row)
    {
        var expect = row.GetProperty("expect");
        var kind = Enum.Parse<QuantityKind>(
            expect.GetProperty("kind").GetString()!,
            ignoreCase: true
        );
        var structure = Describe(
            kind.ToString(),
            expect.TryGetProperty("low", out var low) ? DescribeExpected(low) : null,
            expect.TryGetProperty("high", out var high) ? DescribeExpected(high) : null
        );
        return new DisplayFixtureRow(
            row.GetProperty("id").GetString()!,
            ParseInput(row.GetProperty("input")),
            ParseFraction(row.GetProperty("scale")),
            row.TryGetProperty("view", out var view)
                ? Enum.Parse<UnitSystem>(view.GetString()!, ignoreCase: true)
                : UnitSystem.Us,
            row.TryGetProperty("names", out var names)
                ? new CountNames(
                    names.GetProperty("singular").GetString()!,
                    names.GetProperty("plural").GetString()!
                )
                : null,
            ParseFraction(row.GetProperty("tolerance")),
            structure,
            expect.GetProperty("text").GetString()!
        );
    }

    private static Quantity ParseInput(JsonElement input)
    {
        var kind = input.GetProperty("kind").GetString();
        if (kind == "toTaste")
        {
            return Quantity.ToTaste();
        }
        var unit = input.TryGetProperty("unit", out var code)
            ? Unit.Find(code.GetString()!)!
            : null;
        var amount = ParseFraction(input.GetProperty("amount"));
        return kind switch
        {
            "exact" => Quantity.Exact(amount, unit),
            "approximate" => Quantity.Approximate(amount, unit),
            "range" => Quantity.Range(amount, ParseFraction(input.GetProperty("to")), unit),
            _ => throw new InvalidDataException($"Unknown input kind '{kind}'."),
        };
    }

    private static string DescribeExpected(JsonElement amount)
    {
        var form = Enum.Parse<DisplayForm>(
            amount.GetProperty("form").GetString()!,
            ignoreCase: true
        );
        var exact = amount.GetProperty("exact").GetBoolean();
        var terms = amount
            .GetProperty("terms")
            .EnumerateArray()
            .Select(t =>
                Describe(
                    ParseFraction(t.GetProperty("amount")),
                    t.TryGetProperty("unit", out var unit) ? unit.GetString() : null
                )
            );
        return $"{form}/{(exact ? "exact" : "rounded")}/{string.Join(" + ", terms)}";
    }

    private static Rational ParseFraction(JsonElement fraction) =>
        new(ParseInteger(fraction.GetProperty("n")), ParseInteger(fraction.GetProperty("d")));

    private static BigInteger ParseInteger(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );
}
