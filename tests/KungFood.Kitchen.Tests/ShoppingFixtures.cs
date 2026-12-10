using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class ShoppingFixtures
{
    public static IReadOnlyList<ShoppingFixtureRow> Rows { get; } = Load();

    private static List<ShoppingFixtureRow> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "fixtures", "shopping");
        var rows = new List<ShoppingFixtureRow>();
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
                            [.. f.Value.EnumerateArray().Select(WeightFixtures.ParsePortion)]
                );
            foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
            {
                var food = row.GetProperty("food").GetString()!;
                var expect = row.GetProperty("expect");
                rows.Add(
                    new ShoppingFixtureRow(
                        row.GetProperty("id").GetString()!,
                        food,
                        [
                            .. row.GetProperty("lines")
                                .EnumerateArray()
                                .Select(l => new ShoppingLine(
                                    l.TryGetProperty("quantity", out var quantity)
                                        ? WeightFixtures.ParseQuantity(quantity)
                                        : null,
                                    l.GetProperty("text").GetString()!
                                )),
                        ],
                        foods[food],
                        null,
                        new ShoppingAmount(
                            [
                                .. expect
                                    .GetProperty("parts")
                                    .EnumerateArray()
                                    .Select(WeightFixtures.ParseQuantity),
                            ],
                            expect.GetProperty("estimate").GetBoolean()
                        )
                    )
                );
            }
        }
        return rows;
    }
}
