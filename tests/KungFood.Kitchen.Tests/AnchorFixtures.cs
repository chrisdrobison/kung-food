using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class AnchorFixtures
{
    public static IReadOnlyList<AnchorFixtureRow> Rows { get; } = Load();

    private static List<AnchorFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "anchor");
        var rows = new List<AnchorFixtureRow>();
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

    private static AnchorFixtureRow Parse(JsonElement row)
    {
        var have = row.GetProperty("have");
        var expect = row.GetProperty("expect");
        return new AnchorFixtureRow(
            row.GetProperty("id").GetString()!,
            Line(row.GetProperty("line")),
            Fraction(have.GetProperty("amount")),
            have.TryGetProperty("unit", out var unit) ? Unit.Find(unit.GetString()!) : null,
            row.TryGetProperty("by", out var by) ? by.GetString()! : "unit",
            Optional(row, "lineGrams") ?? Optional(row, "each"),
            expect.TryGetProperty("refused", out var refused) && refused.GetBoolean(),
            Optional(expect, "factor"),
            Optional(expect, "offer")
        );
    }

    private static Quantity Line(JsonElement line)
    {
        var kind = line.GetProperty("kind").GetString();
        if (kind == "toTaste")
        {
            return Quantity.ToTaste();
        }
        var amount = Fraction(line.GetProperty("amount"));
        var unit = line.TryGetProperty("unit", out var code) ? Unit.Find(code.GetString()!) : null;
        return kind switch
        {
            "exact" => Quantity.Exact(amount, unit),
            "approximate" => Quantity.Approximate(amount, unit),
            "range" => Quantity.Range(amount, Fraction(line.GetProperty("to")), unit),
            _ => throw new InvalidOperationException($"Unknown line kind '{kind}'."),
        };
    }

    private static Rational? Optional(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? Fraction(value) : null;

    private static Rational Fraction(JsonElement fraction) =>
        new(Integer(fraction.GetProperty("n")), Integer(fraction.GetProperty("d")));

    private static BigInteger Integer(JsonElement value) =>
        BigInteger.Parse(
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()
        );
}
