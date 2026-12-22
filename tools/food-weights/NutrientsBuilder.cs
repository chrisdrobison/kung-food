using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KungFood.Kitchen;

namespace KungFood.FoodWeights;

/// <summary>
/// Builds the nutrients file: for each mapped food, the amount per 100 g of each nutrient in <see cref="NutrientSpec.All"/>, as the
/// decimal text of the USDA file. A nutrient with no row is left out. Deterministic: the same files give the same bytes. It fails when
/// the mapping does not fit the files (as <see cref="WeightsBuilder"/> does), when a nutrient id has another name or unit than expected,
/// and when an amount is not a plain non-negative decimal or a food has two rows for one nutrient.
/// </summary>
public static partial class NutrientsBuilder
{
    public static NutrientsResult Build(
        string usdaFolder,
        IReadOnlyList<FoodMapping> mapping,
        IReadOnlySet<string> catalogueIds
    )
    {
        WeightsBuilder.CheckMapping(mapping, catalogueIds);
        WeightsBuilder.CheckDescriptions(usdaFolder, mapping);
        CheckNutrients(usdaFolder);

        var byFdcId = ReadAmounts(usdaFolder, mapping);
        var foods = mapping
            .OrderBy(m => m.FoodId, StringComparer.Ordinal)
            .Select(m => (m.FoodId, Amounts: byFdcId.GetValueOrDefault(m.FdcId) ?? []))
            .ToList();

        var report = new NutrientsReport(
            mapping.Count,
            foods.Count(f => f.Amounts.Count > 0),
            Enum.GetValues<Nutrient>()
                .ToDictionary(n => n, n => foods.Count(f => f.Amounts.ContainsKey(n)))
        );
        return new NutrientsResult(SerializeNutrients(foods), report);
    }

    private static void CheckNutrients(string usdaFolder)
    {
        var nutrients = Csv.Read(Path.Combine(usdaFolder, "nutrient.csv"))
            .ToDictionary(r => r["id"], r => (Name: r["name"], Unit: r["unit_name"]));
        foreach (var spec in NutrientSpec.All)
        {
            var id = spec.UsdaId.ToString(CultureInfo.InvariantCulture);
            if (!nutrients.TryGetValue(id, out var actual))
                throw new WeightsException($"Nutrient {id} is not in nutrient.csv.");
            if (
                !string.Equals(actual.Name, spec.Name, StringComparison.Ordinal)
                || !string.Equals(actual.Unit, spec.Unit, StringComparison.Ordinal)
            )
                throw new WeightsException(
                    $"Nutrient {id} is expected to be \"{spec.Name}\" in {spec.Unit}, but nutrient.csv says \"{actual.Name}\" in {actual.Unit}."
                );
        }
    }

    private static Dictionary<int, Dictionary<Nutrient, string>> ReadAmounts(
        string usdaFolder,
        IReadOnlyList<FoodMapping> mapping
    )
    {
        var wanted = mapping.Select(m => m.FdcId).ToHashSet();
        var specs = NutrientSpec.All.ToDictionary(s =>
            s.UsdaId.ToString(CultureInfo.InvariantCulture)
        );
        var amounts = new Dictionary<int, Dictionary<Nutrient, string>>();
        foreach (var row in Csv.Read(Path.Combine(usdaFolder, "food_nutrient.csv")))
        {
            if (
                !int.TryParse(row["fdc_id"], CultureInfo.InvariantCulture, out var fdcId)
                || !wanted.Contains(fdcId)
                || !specs.TryGetValue(row["nutrient_id"], out var spec)
            )
                continue;
            var amount = row["amount"];
            if (!PlainDecimal().IsMatch(amount))
                throw new WeightsException(
                    $"USDA food {fdcId} has \"{amount}\" for nutrient {spec.UsdaId}, which is not a plain non-negative number."
                );
            if (!amounts.TryGetValue(fdcId, out var food))
                amounts[fdcId] = food = [];
            if (!food.TryAdd(spec.Nutrient, amount))
                throw new WeightsException(
                    $"USDA food {fdcId} has two rows for nutrient {spec.UsdaId}."
                );
        }
        return amounts;
    }

    private static string SerializeNutrients(
        List<(string FoodId, Dictionary<Nutrient, string> Amounts)> foods
    )
    {
        var text = new StringBuilder();
        text.Append("{\n \"source\": ")
            .Append(WeightsBuilder.Quote(WeightsBuilder.Source))
            .Append(",\n \"foods\": [\n");
        for (var i = 0; i < foods.Count; i++)
        {
            var (id, amounts) = foods[i];
            text.Append("  {\"id\": ")
                .Append(WeightsBuilder.Quote(id))
                .Append(", \"nutrients\": {")
                .AppendJoin(
                    ", ",
                    Enum.GetValues<Nutrient>()
                        .Where(amounts.ContainsKey)
                        .Select(n =>
                            $"\"{NutrientKeys.GetKey(n)}\": {WeightsBuilder.Quote(amounts[n])}"
                        )
                )
                .Append("}}")
                .Append(i == foods.Count - 1 ? "\n" : ",\n");
        }
        text.Append(" ]\n}\n");
        return text.ToString();
    }

    [GeneratedRegex(@"^\d+(\.\d+)?$")]
    private static partial Regex PlainDecimal();
}
