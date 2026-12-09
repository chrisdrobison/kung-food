using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class ServingsFixtures
{
    public static IReadOnlyList<ServingsFixtureRow> Rows { get; } = Load();

    private static List<ServingsFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "servings");
        var rows = new List<ServingsFixtureRow>();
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

    private static ServingsFixtureRow Parse(JsonElement row)
    {
        var baseYield = row.GetProperty("base");
        var expect = row.GetProperty("expect");
        return new ServingsFixtureRow(
            row.GetProperty("id").GetString()!,
            Fraction(baseYield.GetProperty("amount")),
            Optional(baseYield, "to"),
            Optional(row, "wanted"),
            Optional(row, "factor"),
            expect.TryGetProperty("refused", out var refused) && refused.GetBoolean(),
            Optional(expect, "factor"),
            Optional(expect, "amount"),
            Optional(expect, "to"),
            expect.TryGetProperty("text", out var text) ? text.GetString() : null
        );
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
