using System.Numerics;
using System.Text.Json;

namespace KungFood.Kitchen.Tests;

public static class NutritionFixtures
{
    public static IReadOnlyList<LabelRoundingRow> Rounding { get; } = LoadRounding();

    public static IReadOnlyList<NutritionTotalsRow> Totals { get; } = LoadTotals();

    private static List<LabelRoundingRow> LoadRounding() =>
        [
            .. Rows("label-rounding.json")
                .Select(row => new LabelRoundingRow(
                    row.GetProperty("id").GetString()!,
                    Enum.Parse<Nutrient>(row.GetProperty("nutrient").GetString()!, true),
                    Fraction(row.GetProperty("amount")),
                    row.GetProperty("expect").GetProperty("shown").GetString()!
                )),
        ];

    private static List<NutritionTotalsRow> LoadTotals() =>
        [
            .. Rows("totals.json")
                .Select(row => new NutritionTotalsRow(
                    row.GetProperty("id").GetString()!,
                    row.TryGetProperty("servings", out var servings) ? Fraction(servings) : null,
                    [
                        .. row.GetProperty("lines")
                            .EnumerateArray()
                            .Select(line => new NutritionLine(
                                Fraction(line.GetProperty("grams")),
                                FoodNutrients.From(
                                    line.GetProperty("per100")
                                        .EnumerateObject()
                                        .Select(p =>
                                            (Enum.Parse<Nutrient>(p.Name, true), Fraction(p.Value))
                                        )
                                )
                            )),
                    ],
                    [
                        .. row.GetProperty("expect")
                            .EnumerateArray()
                            .Select(e => new NutrientTotal(
                                Enum.Parse<Nutrient>(e.GetProperty("nutrient").GetString()!, true),
                                Fraction(e.GetProperty("amount")),
                                e.GetProperty("partial").GetBoolean()
                            )),
                    ]
                )),
        ];

    private static IEnumerable<JsonElement> Rows(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "nutrition", file);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return
        [
            .. document.RootElement.GetProperty("rows").EnumerateArray().Select(r => r.Clone()),
        ];
    }

    private static Rational Fraction(JsonElement fraction) =>
        new(
            BigInteger.Parse(fraction.GetProperty("n").GetString()!),
            BigInteger.Parse(fraction.GetProperty("d").GetString()!)
        );
}
