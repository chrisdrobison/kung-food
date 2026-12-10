namespace KungFood.Kitchen;

/// <summary>The preparations a food portion can name ("1 cup, chopped"), and the words in a line that name them.</summary>
public static class PortionPreparations
{
    public static IReadOnlyList<string> All { get; } =
    [
        "chopped",
        "sliced",
        "diced",
        "minced",
        "grated",
        "shredded",
        "mashed",
        "packed",
        "unpacked",
        "sifted",
        "unsifted",
        "melted",
        "whole",
        "halves",
        "ground",
        "crumbled",
        "cubed",
        "crushed",
        "pureed",
        "leaves",
        "drained",
        "whipped",
        "pieces",
        "slivered",
        "quartered",
    ];

    private static readonly Dictionary<string, string> Words = new(
        All.Select(p => new KeyValuePair<string, string>(p, p))
            .Append(new("halved", "halves"))
            .Append(new("puréed", "pureed"))
    );

    /// <summary>The preparation a word of a line names, or null.</summary>
    public static string? FromWord(string word) => Words.GetValueOrDefault(word);
}
