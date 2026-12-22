using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KungFood.Kitchen;

namespace KungFood.FoodWeights;

/// <summary>
/// Builds the weights file from the USDA SR Legacy tables and the mapping of catalogue foods to USDA foods. Deterministic: the same
/// files give the same bytes. It fails when a mapped USDA id is missing, its description is not the one in the mapping, or a mapped
/// food is not in the catalogue.
/// </summary>
public static partial class WeightsBuilder
{
    public const string Source =
        "USDA FoodData Central, SR Legacy (April 2018), public domain (CC0 1.0)";

    public static WeightsResult Build(
        string usdaFolder,
        IReadOnlyList<FoodMapping> mapping,
        IReadOnlySet<string> catalogueIds
    )
    {
        CheckMapping(mapping, catalogueIds);
        CheckDescriptions(usdaFolder, mapping);

        var wanted = mapping
            .Select(m => m.FdcId.ToString(CultureInfo.InvariantCulture))
            .ToHashSet();
        var rowsByFood = ReadRows(usdaFolder, wanted);
        var dropped = new Dictionary<DropReason, int>();
        var rowsRead = 0;
        var foods = new List<(FoodMapping Mapping, List<ChosenPortion> Portions)>();
        foreach (var food in mapping.OrderBy(m => m.FoodId, StringComparer.Ordinal))
        {
            var rows = rowsByFood.GetValueOrDefault(
                food.FdcId.ToString(CultureInfo.InvariantCulture)
            ) ?? [];
            rowsRead += rows.Count;
            foods.Add((food, Choose(rows, dropped)));
        }

        var json = SerializeWeights(foods);
        var report = new WeightsReport(
            mapping.Count,
            foods.Count(f => f.Portions.Count > 0),
            rowsRead,
            foods.Sum(f => f.Portions.Count),
            dropped
        );
        return new WeightsResult(json, report);
    }

    public static IReadOnlyList<FoodMapping> ReadMapping(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return
        [
            .. document
                .RootElement.GetProperty("foods")
                .EnumerateArray()
                .Select(f => new FoodMapping(
                    f.GetProperty("id").GetString()!,
                    f.GetProperty("fdcId").GetInt32(),
                    f.GetProperty("description").GetString()!
                )),
        ];
    }

    public static IReadOnlySet<string> ReadCatalogueIds(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document
            .RootElement.GetProperty("foods")
            .EnumerateArray()
            .Select(f => f.GetProperty("id").GetString()!)
            .ToHashSet();
    }

    internal static void CheckMapping(
        IReadOnlyList<FoodMapping> mapping,
        IReadOnlySet<string> catalogueIds
    )
    {
        foreach (var food in mapping)
            if (!catalogueIds.Contains(food.FoodId))
                throw new WeightsException(
                    $"The mapping names '{food.FoodId}', which is not a catalogue food."
                );
        var repeated = mapping.GroupBy(m => m.FoodId).FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null)
            throw new WeightsException($"The mapping lists '{repeated.Key}' more than once.");
    }

    internal static void CheckDescriptions(string usdaFolder, IReadOnlyList<FoodMapping> mapping)
    {
        var descriptions = new Dictionary<string, string>();
        foreach (var row in Csv.Read(Path.Combine(usdaFolder, "food.csv")))
            descriptions[row["fdc_id"]] = row["description"];

        foreach (var food in mapping)
        {
            if (
                !descriptions.TryGetValue(
                    food.FdcId.ToString(CultureInfo.InvariantCulture),
                    out var actual
                )
            )
                throw new WeightsException(
                    $"'{food.FoodId}' maps to USDA food {food.FdcId}, which is not in food.csv."
                );
            if (!string.Equals(actual, food.Description, StringComparison.Ordinal))
                throw new WeightsException(
                    $"'{food.FoodId}' maps to USDA food {food.FdcId} as \"{food.Description}\", but food.csv now says \"{actual}\"."
                );
        }
    }

    private static Dictionary<string, List<PortionRow>> ReadRows(
        string usdaFolder,
        HashSet<string> wanted
    )
    {
        var rows = new Dictionary<string, List<PortionRow>>();
        foreach (var row in Csv.Read(Path.Combine(usdaFolder, "food_portion.csv")))
        {
            var fdcId = row["fdc_id"];
            if (!wanted.Contains(fdcId))
                continue;
            if (!rows.TryGetValue(fdcId, out var list))
                rows[fdcId] = list = [];
            list.Add(
                new PortionRow(
                    int.Parse(row["id"], CultureInfo.InvariantCulture),
                    int.TryParse(row["seq_num"], CultureInfo.InvariantCulture, out var sequence)
                        ? sequence
                        : int.MaxValue,
                    row["amount"],
                    row["modifier"],
                    row["gram_weight"]
                )
            );
        }
        return rows;
    }

    private sealed record Candidate(PortionRow Row, ModifierPortion Portion, decimal Amount);

    private static List<ChosenPortion> Choose(
        List<PortionRow> rows,
        Dictionary<DropReason, int> dropped
    )
    {
        var candidates = new List<Candidate>();
        foreach (var row in rows.OrderBy(r => r.Sequence).ThenBy(r => r.Id))
        {
            var amount = Normalize(row.Amount);
            var grams = Normalize(row.Grams);
            if (amount is null || grams is null || IsZero(amount) || IsZero(grams))
            {
                CountDrop(dropped, DropReason.BadNumber);
                continue;
            }
            var reading = ModifierReader.Read(row.Modifier);
            if (reading.Dropped is { } reason)
            {
                CountDrop(dropped, reason);
                continue;
            }
            candidates.AddRange(
                reading.Portions.Select(p => new Candidate(
                    row,
                    p,
                    decimal.Parse(amount, CultureInfo.InvariantCulture)
                ))
            );
        }

        var chosen = candidates
            .GroupBy(c => (c.Portion.Measure, c.Portion.Preparation))
            .Select(g =>
                g.OrderBy(c => c.Portion.FromAlternatives)
                    .ThenBy(c => c.Amount != 1m)
                    .ThenBy(c => c.Portion.HasDetail)
                    .ThenBy(c => c.Row.Sequence)
                    .ThenBy(c => c.Row.Id)
                    .First()
            )
            .ToList();

        var keptRows = chosen.Select(c => c.Row.Id).ToHashSet();
        var lost = candidates.Select(c => c.Row.Id).Distinct().Count(id => !keptRows.Contains(id));
        if (lost > 0)
            dropped[DropReason.Duplicate] = dropped.GetValueOrDefault(DropReason.Duplicate) + lost;

        return
        [
            .. chosen
                .Select(c => new ChosenPortion(
                    c.Portion.Measure,
                    c.Portion.Preparation,
                    Normalize(c.Row.Amount)!,
                    Normalize(c.Row.Grams)!
                ))
                .OrderBy(p => PortionMeasures.All.ToList().IndexOf(p.Measure))
                .ThenBy(p => p.Preparation is not null)
                .ThenBy(p => p.Preparation, StringComparer.Ordinal),
        ];
    }

    private static void CountDrop(Dictionary<DropReason, int> dropped, DropReason reason) =>
        dropped[reason] = dropped.GetValueOrDefault(reason) + 1;

    private static bool IsZero(string decimalText) =>
        decimal.Parse(decimalText, CultureInfo.InvariantCulture) <= 0;

    /// <summary>The text of a non-negative decimal with trailing zeros removed, or null when it is not a plain decimal.</summary>
    public static string? Normalize(string text)
    {
        var trimmed = text.Trim();
        if (!PlainDecimal().IsMatch(trimmed))
            return null;
        if (trimmed.Contains('.'))
            trimmed = trimmed.TrimEnd('0').TrimEnd('.');
        trimmed = trimmed.TrimStart('0');
        if (trimmed.Length == 0 || trimmed[0] == '.')
            trimmed = "0" + trimmed;
        return trimmed;
    }

    private static string SerializeWeights(
        List<(FoodMapping Mapping, List<ChosenPortion> Portions)> foods
    )
    {
        var text = new StringBuilder();
        text.Append("{\n \"source\": ").Append(Quote(Source)).Append(",\n \"foods\": [\n");
        for (var i = 0; i < foods.Count; i++)
        {
            var (mapping, portions) = foods[i];
            text.Append("  {\"id\": ")
                .Append(Quote(mapping.FoodId))
                .Append(", \"fdcId\": ")
                .Append(mapping.FdcId.ToString(CultureInfo.InvariantCulture))
                .Append(", \"portions\": [");
            for (var j = 0; j < portions.Count; j++)
            {
                var p = portions[j];
                text.Append(j == 0 ? "\n   " : ",\n   ")
                    .Append("{\"measure\": ")
                    .Append(Quote(p.Measure));
                if (p.Preparation is not null)
                    text.Append(", \"preparation\": ").Append(Quote(p.Preparation));
                text.Append(", \"amount\": ")
                    .Append(Quote(p.Amount))
                    .Append(", \"grams\": ")
                    .Append(Quote(p.Grams))
                    .Append('}');
            }
            text.Append(portions.Count == 0 ? "" : "\n  ").Append("]}");
            text.Append(i == foods.Count - 1 ? "\n" : ",\n");
        }
        text.Append(" ]\n}\n");
        return text.ToString();
    }

    internal static string Quote(string value) => JsonSerializer.Serialize(value);

    [GeneratedRegex(@"^\d+(\.\d+)?$")]
    private static partial Regex PlainDecimal();
}
