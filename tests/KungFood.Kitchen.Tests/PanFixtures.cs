using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class PanFixtures
{
    public static IReadOnlyList<PanFixtureRow> Rows { get; } = Load();

    private static List<PanFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "pan");
        var rows = new List<PanFixtureRow>();
        foreach (
            var path in Directory
                .GetFiles(directory, "*.json")
                .OrderBy(p => p, StringComparer.Ordinal)
        )
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
            {
                var expect = row.GetProperty("expect");
                rows.Add(
                    new PanFixtureRow(
                        row.GetProperty("id").GetString()!,
                        ReadPan(row.GetProperty("recipe")),
                        ReadPan(row.GetProperty("yours")),
                        expect.TryGetProperty("refused", out var refused) && refused.GetBoolean(),
                        ParseOptionalFraction(expect, "factor"),
                        ParseOptionalFraction(expect, "offer")
                    )
                );
            }
        }
        return rows;
    }

    private static Pan ReadPan(JsonElement pan)
    {
        var unit = pan.GetProperty("unit").GetString() switch
        {
            "in" => PanUnit.Inch,
            "cm" => PanUnit.Centimetre,
            var other => throw new InvalidOperationException($"Unknown pan unit '{other}'."),
        };
        return pan.GetProperty("shape").GetString() switch
        {
            "round" => Pan.Round(ParseFraction(pan.GetProperty("size")), unit),
            "square" => Pan.Square(ParseFraction(pan.GetProperty("size")), unit),
            "rectangle" => Pan.Rectangle(
                ParseFraction(pan.GetProperty("width")),
                ParseFraction(pan.GetProperty("length")),
                unit
            ),
            var other => throw new InvalidOperationException($"Unknown pan shape '{other}'."),
        };
    }

    private static Rational? ParseOptionalFraction(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? ParseFraction(value) : null;

    private static Rational ParseFraction(JsonElement fraction) =>
        new(ParseInteger(fraction.GetProperty("n")), ParseInteger(fraction.GetProperty("d")));

    private static BigInteger ParseInteger(JsonElement value) =>
        BigInteger.Parse(value.GetString()!);
}
