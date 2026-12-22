namespace KungFood.Kitchen;

/// <summary>
/// The measures a food portion can be stated in: a volume (a <see cref="Unit"/> code), a size, or a piece. The lists are fixed so the
/// USDA reader, the catalogue and the engine agree on them.
/// </summary>
public static class PortionMeasures
{
    public static IReadOnlyList<string> Volume { get; } = ["cup", "tbsp", "tsp", "floz"];

    public static IReadOnlyList<string> Sizes { get; } =
    ["small", "medium", "large", "extra-large"];

    public static IReadOnlyList<string> Pieces { get; } =
    [
        "clove",
        "stick",
        "slice",
        "piece",
        "each",
        "leaf",
        "sprig",
        "stalk",
        "head",
        "bunch",
        "can",
        "bulb",
        "ear",
        "pod",
    ];

    public static IReadOnlyList<string> All { get; } = [.. Volume, .. Sizes, .. Pieces];

    public static bool IsVolume(string measure) => Volume.Contains(measure);

    public static bool IsCount(string measure) =>
        Sizes.Contains(measure) || Pieces.Contains(measure);

    /// <summary>The volume unit of a volume measure, or null for a size or a piece.</summary>
    public static Unit? FindUnit(string measure) => IsVolume(measure) ? Unit.Find(measure) : null;
}
