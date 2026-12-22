using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class SubRecipeFixtures
{
    public static IReadOnlyList<SubRecipeFixtureRow> Rows { get; } = Load();

    private static List<SubRecipeFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "sub-recipe");
        var rows = new List<SubRecipeFixtureRow>();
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

    private static SubRecipeFixtureRow Parse(JsonElement row)
    {
        var expect = row.GetProperty("expect");
        var hasYield = row.TryGetProperty("yield", out var yield);
        return new SubRecipeFixtureRow(
            row.GetProperty("id").GetString()!,
            row.TryGetProperty("line", out var line) ? ParseLineQuantity(line) : null,
            row.TryGetProperty("food", out var food) ? food.GetString() : null,
            hasYield ? ParseFraction(yield.GetProperty("amount")) : null,
            hasYield && yield.TryGetProperty("unit", out var unit) ? unit.GetString() : null,
            expect.TryGetProperty("factor", out var factor) ? ParseFraction(factor) : null
        );
    }

    private static Quantity ParseLineQuantity(JsonElement line)
    {
        var kind = line.GetProperty("kind").GetString();
        if (kind == "toTaste")
        {
            return Quantity.ToTaste();
        }
        var amount = ParseFraction(line.GetProperty("amount"));
        var unit = line.TryGetProperty("unit", out var code) ? Unit.Find(code.GetString()!) : null;
        return kind switch
        {
            "exact" => Quantity.Exact(amount, unit),
            "approximate" => Quantity.Approximate(amount, unit),
            "range" => Quantity.Range(amount, ParseFraction(line.GetProperty("to")), unit),
            _ => throw new InvalidOperationException($"Unknown line kind '{kind}'."),
        };
    }

    private static Rational ParseFraction(JsonElement fraction) =>
        new(ParseInteger(fraction.GetProperty("n")), ParseInteger(fraction.GetProperty("d")));

    private static BigInteger ParseInteger(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );
}
