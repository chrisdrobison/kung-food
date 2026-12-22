using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class NutritionFixtures
{
    public static IReadOnlyList<LabelRoundingFixtureRow> Rounding { get; } = LoadRounding();

    public static IReadOnlyList<NutritionTotalsFixtureRow> Totals { get; } = LoadTotals();

    private static List<LabelRoundingFixtureRow> LoadRounding() =>
        [
            .. ReadRows("label-rounding.json")
                .Select(row => new LabelRoundingFixtureRow(
                    row.GetProperty("id").GetString()!,
                    Enum.Parse<Nutrient>(row.GetProperty("nutrient").GetString()!, true),
                    ParseFraction(row.GetProperty("amount")),
                    row.GetProperty("expect").GetProperty("shown").GetString()!
                )),
        ];

    private static List<NutritionTotalsFixtureRow> LoadTotals() =>
        [
            .. ReadRows("totals.json")
                .Select(row => new NutritionTotalsFixtureRow(
                    row.GetProperty("id").GetString()!,
                    row.TryGetProperty("servings", out var servings)
                        ? ParseFraction(servings)
                        : null,
                    [
                        .. row.GetProperty("lines")
                            .EnumerateArray()
                            .Select(line => new NutritionLine(
                                ParseFraction(line.GetProperty("grams")),
                                FoodNutrients.From(
                                    line.GetProperty("per100")
                                        .EnumerateObject()
                                        .Select(p =>
                                            (
                                                Enum.Parse<Nutrient>(p.Name, true),
                                                ParseFraction(p.Value)
                                            )
                                        )
                                )
                            )),
                    ],
                    [
                        .. row.GetProperty("expect")
                            .EnumerateArray()
                            .Select(e => new NutrientTotal(
                                Enum.Parse<Nutrient>(e.GetProperty("nutrient").GetString()!, true),
                                ParseFraction(e.GetProperty("amount")),
                                e.GetProperty("partial").GetBoolean()
                            )),
                    ]
                )),
        ];

    private static IEnumerable<JsonElement> ReadRows(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "nutrition", file);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return
        [
            .. document.RootElement.GetProperty("rows").EnumerateArray().Select(r => r.Clone()),
        ];
    }

    private static Rational ParseFraction(JsonElement fraction) =>
        new(
            BigInteger.Parse(fraction.GetProperty("n").GetString()!),
            BigInteger.Parse(fraction.GetProperty("d").GetString()!)
        );
}
