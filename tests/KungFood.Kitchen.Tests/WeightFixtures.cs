using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class WeightFixtures
{
    public static IReadOnlyList<WeightFixtureRow> Rows { get; } = Load();

    private static List<WeightFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "weights");
        var rows = new List<WeightFixtureRow>();
        foreach (
            var path in Directory
                .GetFiles(directory, "*.json")
                .OrderBy(p => p, StringComparer.Ordinal)
        )
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var foods = document
                .RootElement.GetProperty("foods")
                .EnumerateObject()
                .ToDictionary(
                    f => f.Name,
                    f =>
                        (IReadOnlyList<WeightPortion>)
                            [.. f.Value.EnumerateArray().Select(ParsePortion)]
                );
            var unsized = document.RootElement.TryGetProperty("unsized", out var defaults)
                ? defaults.EnumerateObject().ToDictionary(d => d.Name, d => d.Value.GetString()!)
                : [];
            foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
            {
                var food = row.GetProperty("food").GetString()!;
                var line = row.GetProperty("line");
                rows.Add(
                    new WeightFixtureRow(
                        row.GetProperty("id").GetString()!,
                        food,
                        line.GetProperty("text").GetString()!,
                        line.TryGetProperty("quantity", out var quantity)
                            ? ParseQuantity(quantity)
                            : null,
                        foods[food],
                        row.TryGetProperty("household", out var household)
                            ? [.. household.EnumerateArray().Select(ParseHousehold)]
                            : [],
                        unsized.GetValueOrDefault(food),
                        ParseExpected(row.GetProperty("expect"))
                    )
                );
            }
        }
        return rows;
    }

    internal static WeightPortion ParsePortion(JsonElement portion) =>
        new(
            portion.GetProperty("measure").GetString()!,
            portion.TryGetProperty("preparation", out var preparation)
                ? preparation.GetString()
                : null,
            ParseFraction(portion.GetProperty("amount")),
            ParseFraction(portion.GetProperty("grams"))
        );

    private static WeightPortion ParseHousehold(JsonElement weight) =>
        new(
            weight.GetProperty("measure").GetString()!,
            weight.TryGetProperty("preparation", out var preparation)
                ? preparation.GetString()
                : null,
            Rational.One,
            ParseFraction(weight.GetProperty("grams")),
            WeightSource.Household
        );

    internal static Quantity ParseQuantity(JsonElement input)
    {
        var kind = input.GetProperty("kind").GetString();
        if (kind == "toTaste")
            return Quantity.ToTaste();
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

    private static FoodWeight? ParseExpected(JsonElement expect) =>
        expect.TryGetProperty("none", out var none) && none.GetBoolean()
            ? null
            : new FoodWeight(
                ParseFraction(expect.GetProperty("grams")),
                expect.TryGetProperty("to", out var to) ? ParseFraction(to) : null,
                expect.GetProperty("estimated").GetBoolean(),
                expect.TryGetProperty("basis", out var basis)
                    ? new WeightBasis(
                        basis.GetProperty("measure").GetString()!,
                        basis.TryGetProperty("preparation", out var preparation)
                            ? preparation.GetString()
                            : null,
                        ParseFraction(basis.GetProperty("grams"))
                    )
                    : null,
                expect.TryGetProperty("source", out var source) && source.GetString() == "household"
                    ? WeightSource.Household
                    : WeightSource.Usda
            );

    internal static Rational ParseFraction(JsonElement fraction) =>
        new(ParseInteger(fraction.GetProperty("n")), ParseInteger(fraction.GetProperty("d")));

    private static BigInteger ParseInteger(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );
}
