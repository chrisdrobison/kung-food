using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class ScaleModeFixtures
{
    public static IReadOnlyList<ScaleModeFixtureRow> Rows { get; } = Load();

    private static List<ScaleModeFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "scale-modes");
        var rows = new List<ScaleModeFixtureRow>();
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
                    new ScaleModeFixtureRow(
                        row.GetProperty("id").GetString()!,
                        ParseQuantity(row.GetProperty("input")),
                        Fraction(row.GetProperty("scale")),
                        Enum.Parse<ScaleMode>(row.GetProperty("mode").GetString()!, true),
                        row.TryGetProperty("view", out var view) ? view.GetString()! : "us",
                        row.TryGetProperty("names", out var names)
                            ? new CountNames(
                                names.GetProperty("singular").GetString()!,
                                names.GetProperty("plural").GetString()!
                            )
                            : null,
                        row.TryGetProperty("weight", out var weight)
                            ? new FoodWeight(
                                Fraction(weight.GetProperty("grams")),
                                null,
                                Estimated: true
                            )
                            : null,
                        expect.GetProperty("text").GetString()!,
                        expect.GetProperty("tasteAndAdjust").GetBoolean()
                    )
                );
            }
        }
        return rows;
    }

    private static Quantity ParseQuantity(JsonElement input)
    {
        var kind = input.GetProperty("kind").GetString();
        if (kind == "toTaste")
        {
            return Quantity.ToTaste();
        }
        var unit = input.TryGetProperty("unit", out var code)
            ? Unit.Find(code.GetString()!)!
            : null;
        var amount = Fraction(input.GetProperty("amount"));
        return kind switch
        {
            "exact" => Quantity.Exact(amount, unit),
            "approximate" => Quantity.Approximate(amount, unit),
            "range" => Quantity.Range(amount, Fraction(input.GetProperty("to")), unit),
            _ => throw new InvalidDataException($"Unknown quantity kind '{kind}'."),
        };
    }

    private static Rational Fraction(JsonElement fraction) =>
        new(Integer(fraction.GetProperty("n")), Integer(fraction.GetProperty("d")));

    private static BigInteger Integer(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );
}
