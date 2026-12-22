using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class ParserFixtures
{
    public static IReadOnlyList<ParserFixtureRow> Rows { get; } = Load();

    public static string Describe(ParsedIngredientLine line) =>
        line.IsParsed
            ? Describe(line.Quantity is null ? null : Describe(line.Quantity), line.Food, line.Note)
            : "unparsed";

    private static string Describe(Quantity quantity) =>
        $"{quantity.Kind} {quantity.Lo}{(quantity.Hi is { } hi ? $"..{hi}" : "")} {quantity.Unit?.Code ?? "-"}";

    private static string Describe(string? quantity, string? food, string? note) =>
        $"quantity=[{quantity}] food=[{food}] note=[{note}]";

    private static List<ParserFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "parse");
        var rows = new List<ParserFixtureRow>();
        foreach (
            var path in Directory
                .GetFiles(directory, "*.json")
                .OrderBy(p => p, StringComparer.Ordinal)
        )
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
            {
                rows.Add(
                    new ParserFixtureRow(
                        row.GetProperty("id").GetString()!,
                        row.GetProperty("input").GetString()!,
                        DescribeExpected(row.GetProperty("expect"))
                    )
                );
            }
        }
        return rows;
    }

    private static string DescribeExpected(JsonElement expect)
    {
        if (!expect.GetProperty("parsed").GetBoolean())
        {
            return "unparsed";
        }
        return Describe(
            expect.TryGetProperty("quantity", out var quantity) ? DescribeQuantity(quantity) : null,
            expect.GetProperty("food").GetString(),
            expect.TryGetProperty("note", out var note) ? note.GetString() : null
        );
    }

    private static string DescribeQuantity(JsonElement quantity)
    {
        var kind = Enum.Parse<QuantityKind>(quantity.GetProperty("kind").GetString()!, true);
        var high = quantity.TryGetProperty("to", out var to) ? $"..{ParseFraction(to)}" : "";
        var unit = quantity.TryGetProperty("unit", out var code) ? code.GetString() : "-";
        return $"{kind} {ParseFraction(quantity.GetProperty("amount"))}{high} {unit}";
    }

    private static Rational ParseFraction(JsonElement fraction) =>
        new(
            BigInteger.Parse(fraction.GetProperty("n").GetString()!),
            BigInteger.Parse(fraction.GetProperty("d").GetString()!)
        );
}
