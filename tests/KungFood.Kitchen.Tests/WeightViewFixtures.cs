using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class WeightViewFixtures
{
    public static IReadOnlyList<WeightViewFixtureRow> Rows { get; } = Load();

    private static List<WeightViewFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "weight-view");
        var rows = new List<WeightViewFixtureRow>();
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
                    new WeightViewFixtureRow(
                        row.GetProperty("id").GetString()!,
                        ParseQuantity(row.GetProperty("input")),
                        row.TryGetProperty("weight", out var weight) ? ParseWeight(weight) : null,
                        ParseFraction(row.GetProperty("scale")),
                        row.TryGetProperty("view", out var view) && view.GetString() == "us"
                            ? UnitSystem.Us
                            : UnitSystem.Metric,
                        expect.GetProperty("text").GetString()!,
                        expect.GetProperty("estimate").GetBoolean()
                    )
                );
            }
        }
        return rows;
    }

    private static FoodWeight ParseWeight(JsonElement weight) =>
        new(
            ParseFraction(weight.GetProperty("grams")),
            weight.TryGetProperty("gramsTo", out var to) ? ParseFraction(to) : null,
            Estimated: true,
            Source: weight.TryGetProperty("source", out var source)
            && source.GetString() == "household"
                ? WeightSource.Household
                : WeightSource.Usda
        );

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
