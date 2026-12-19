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
                        Optional(expect, "factor"),
                        Optional(expect, "offer")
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
            "round" => Pan.Round(Fraction(pan.GetProperty("size")), unit),
            "square" => Pan.Square(Fraction(pan.GetProperty("size")), unit),
            "rectangle" => Pan.Rectangle(
                Fraction(pan.GetProperty("width")),
                Fraction(pan.GetProperty("length")),
                unit
            ),
            var other => throw new InvalidOperationException($"Unknown pan shape '{other}'."),
        };
    }

    private static Rational? Optional(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? Fraction(value) : null;

    private static Rational Fraction(JsonElement fraction) =>
        new(Integer(fraction.GetProperty("n")), Integer(fraction.GetProperty("d")));

    private static BigInteger Integer(JsonElement value) => BigInteger.Parse(value.GetString()!);
}
