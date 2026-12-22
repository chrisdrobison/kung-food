using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class ScaleModeFixtures
{
    public static IReadOnlyList<ScaleModeFixtureRow> Rows { get; } = Load();

    private static List<ScaleModeFixtureRow> Load()
    {
        var path = Path.Combine(
            AppContext.BaseDirectory,
            "fixtures",
            "scale-modes",
            "scale-modes.json"
        );
        var rows = new List<ScaleModeFixtureRow>();
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
        {
            var expect = row.GetProperty("expect");
            rows.Add(
                new ScaleModeFixtureRow(
                    row.GetProperty("id").GetString()!,
                    ParseQuantity(row.GetProperty("input")),
                    ParseFraction(row.GetProperty("scale")),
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
                            ParseFraction(weight.GetProperty("grams")),
                            null,
                            Estimated: true
                        )
                        : null,
                    expect.GetProperty("text").GetString()!,
                    expect.GetProperty("tasteAndAdjust").GetBoolean(),
                    expect.TryGetProperty("notScaled", out var notScaled) && notScaled.GetBoolean()
                )
            );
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
        var amount = ParseFraction(input.GetProperty("amount"));
        return kind switch
        {
            "exact" => Quantity.Exact(amount, unit),
            "approximate" => Quantity.Approximate(amount, unit),
            "range" => Quantity.Range(amount, ParseFraction(input.GetProperty("to")), unit),
            _ => throw new InvalidDataException($"Unknown quantity kind '{kind}'."),
        };
    }

    private static Rational ParseFraction(JsonElement fraction) =>
        new(ParseInteger(fraction.GetProperty("n")), ParseInteger(fraction.GetProperty("d")));

    private static BigInteger ParseInteger(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );
}
