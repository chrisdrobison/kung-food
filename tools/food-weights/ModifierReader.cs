using System.Text.RegularExpressions;
using KungFood.Kitchen;

namespace KungFood.FoodWeights;

/// <summary>
/// Reads the <c>modifier</c> of a USDA portion ("cup, chopped", "large (2-3/4" dia)", "clove") into a measure and a preparation from the
/// fixed lists in <see cref="PortionMeasures"/> and <see cref="PortionPreparations"/>. Anything it cannot read with certainty is dropped.
/// </summary>
public static partial class ModifierReader
{
    private static readonly Dictionary<string, string> VolumeNames = new()
    {
        ["cup"] = "cup",
        ["cups"] = "cup",
        ["tbsp"] = "tbsp",
        ["tbsps"] = "tbsp",
        ["tablespoon"] = "tbsp",
        ["tablespoons"] = "tbsp",
        ["tsp"] = "tsp",
        ["tsps"] = "tsp",
        ["teaspoon"] = "tsp",
        ["teaspoons"] = "tsp",
        ["fl oz"] = "floz",
    };

    private static readonly Dictionary<string, string> PieceNames = new()
    {
        ["clove"] = "clove",
        ["cloves"] = "clove",
        ["stick"] = "stick",
        ["sticks"] = "stick",
        ["slice"] = "slice",
        ["slices"] = "slice",
        ["piece"] = "piece",
        ["pieces"] = "piece",
        ["each"] = "each",
        ["leaf"] = "leaf",
        ["leaves"] = "leaf",
        ["sprig"] = "sprig",
        ["sprigs"] = "sprig",
        ["stalk"] = "stalk",
        ["stalks"] = "stalk",
        ["head"] = "head",
        ["heads"] = "head",
        ["bunch"] = "bunch",
        ["bunches"] = "bunch",
        ["can"] = "can",
        ["cans"] = "can",
        ["bulb"] = "bulb",
        ["bulbs"] = "bulb",
        ["ear"] = "ear",
        ["ears"] = "ear",
        ["pod"] = "pod",
        ["pods"] = "pod",
    };

    private static readonly Dictionary<string, string> PreparationNames = new(
        PortionPreparations.All.Select(p => new KeyValuePair<string, string>(p, p))
    )
    {
        ["slices"] = "sliced",
        ["cubes"] = "cubed",
    };

    private static readonly HashSet<string> DimensionWords =
    [
        "approx",
        "approx.",
        "about",
        "to",
        "dia",
        "dia.",
        "diameter",
        "long",
        "high",
        "thick",
        "per",
        "lb",
        "pound",
        "in",
        "in.",
        "x",
    ];

    public static ModifierReading Read(string modifier)
    {
        var text = Spaces().Replace(modifier.ToLowerInvariant().Trim(), " ");
        if (text.Contains("nlea") || text.Contains("serving"))
            return ModifierReading.Drop(DropReason.Serving);

        if (VolumeMeasure().Match(text) is { Success: true } volume)
            return ReadVolume(VolumeNames[volume.Value], text[volume.Length..]);
        if (SizeMeasure().Match(text) is { Success: true } size)
            return ReadSize(size.Value.Replace(' ', '-'), text[size.Length..]);
        if (PieceMeasure().Match(text) is { Success: true } piece)
            return text.Length == piece.Length
                ? CreateSingleReading(PieceNames[piece.Value], null, false, false)
                : ModifierReading.Drop(
                    PackageWords().IsMatch(text) ? DropReason.Package : DropReason.UnreadableDetail
                );

        return ModifierReading.Drop(Classify(text));
    }

    private static ModifierReading ReadVolume(string measure, string rest)
    {
        if (rest.Length == 0)
            return CreateSingleReading(measure, null, false, false);
        if (rest == " (not packed)")
            return CreateSingleReading(measure, "unpacked", false, false);
        if (rest == " (8 fl oz)" && measure == "cup")
            return CreateSingleReading(measure, null, false, true);
        if (rest[0] is not (',' or ' '))
            return ModifierReading.Drop(DropReason.UnreadableDetail);

        var parts = rest.TrimStart(',').Trim().Split(" or ");
        var preparations = parts.Select(p => PreparationNames.GetValueOrDefault(p)).ToList();
        if (preparations.Any(p => p is null) || preparations.Distinct().Count() != parts.Length)
            return ModifierReading.Drop(DropReason.UnreadableDetail);

        return new ModifierReading(
            [.. preparations.Select(p => new ModifierPortion(measure, p, parts.Length > 1, false))],
            null
        );
    }

    private static ModifierReading ReadSize(string measure, string rest)
    {
        var detail = false;
        if (rest.StartsWith(" whole", StringComparison.Ordinal))
            rest = rest[" whole".Length..];
        if (rest.Length > 0)
        {
            if (rest[0] != ' ' || !IsDimension(rest.Trim()))
                return ModifierReading.Drop(DropReason.UnreadableDetail);
            detail = true;
        }
        return CreateSingleReading(measure, null, false, detail);
    }

    private static bool IsDimension(string parenthetical)
    {
        if (parenthetical.Length < 3 || parenthetical[0] != '(' || parenthetical[^1] != ')')
            return false;
        var tokens = parenthetical[1..^1].Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        var measured = false;
        foreach (var token in tokens)
        {
            if (DimensionWords.Contains(token))
                measured |= token is "dia" or "dia." or "diameter" or "long" or "high" or "thick";
            else if (NumberToken().IsMatch(token))
                measured |= token.Contains('"');
            else
                return false;
        }
        return measured;
    }

    private static DropReason Classify(string text)
    {
        if (WeightStart().IsMatch(text))
            return DropReason.WeightUnit;
        if (PackageWords().IsMatch(text))
            return DropReason.Package;
        return DropReason.OtherMeasure;
    }

    private static ModifierReading CreateSingleReading(
        string measure,
        string? preparation,
        bool alternative,
        bool detail
    ) => new([new ModifierPortion(measure, preparation, alternative, detail)], null);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(
        @"^(cups?|tbsps?|tablespoons?|tsps?|teaspoons?|fl oz)(?=$|[ ,(])",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex VolumeMeasure();

    [GeneratedRegex(
        @"^(extra large|extra-large|small|medium|large)(?=$|[ ,(])",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex SizeMeasure();

    [GeneratedRegex(
        @"^(cloves?|sticks?|slices?|pieces?|each|leaf|leaves|sprigs?|stalks?|heads?|bunch(es)?|cans?|bulbs?|ears?|pods?)(?=$|[ ,(])",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex PieceMeasure();

    [GeneratedRegex(@"^(oz|ounces?|lbs?|pounds?)(?=$|[ ,(])", RegexOptions.CultureInvariant)]
    private static partial Regex WeightStart();

    [GeneratedRegex(
        @"^(package|pkg|jar|packet|container|box|envelope|bottle|carton|bag|pouch|can )|gerber|beech-nut|heinz|mcdonald|brand",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex PackageWords();

    [GeneratedRegex(@"^[0-9+\-/.x""]+$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberToken();
}
