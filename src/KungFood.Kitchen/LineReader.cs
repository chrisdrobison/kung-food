using System.Text.RegularExpressions;

namespace KungFood.Kitchen;

/// <summary>Reads the words of an ingredient line that choose a portion. Pure text rules, no food knowledge.</summary>
internal static partial class LineReader
{
    private static readonly Dictionary<string, string> PieceWords = new()
    {
        ["clove"] = "clove",
        ["cloves"] = "clove",
        ["stick"] = "stick",
        ["sticks"] = "stick",
        ["slice"] = "slice",
        ["slices"] = "slice",
        ["piece"] = "piece",
        ["pieces"] = "piece",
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

    private static readonly HashSet<string> LoosePackedWords = ["not", "loosely", "lightly"];

    public static LineReading Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new LineReading(null, null, []);

        var plain = Parentheses().Replace(text.ToLowerInvariant(), " ");
        var cut = plain.IndexOfAny([',', ';']);
        var head = SplitWords(cut < 0 ? plain : plain[..cut]);
        var tail = SplitWords(cut < 0 ? "" : plain[(cut + 1)..]);

        string? size = null;
        string? piece = null;
        var i = 0;
        while (i < head.Count)
        {
            if (FindSizeAt(head, i) is { } found)
            {
                size ??= found.Size;
                i += found.Length;
            }
            else if (PieceWords.TryGetValue(head[i], out var word))
            {
                piece ??= word;
                i++;
            }
            else
                break;
        }

        for (; size is null && i < head.Count; i++)
            size = FindSizeAt(head, i)?.Size;
        if (size is null && tail.Count > 0)
            size = FindSizeAt(tail, 0)?.Size;
        if (piece is null && head.Count > 0 && PieceWords.TryGetValue(head[^1], out var closing))
            piece = closing;

        return new LineReading(size, piece, FindPreparations([.. head, .. tail]));
    }

    private static List<string> FindPreparations(List<string> words)
    {
        var found = new List<string>();
        for (var i = 0; i < words.Count; i++)
        {
            var preparation =
                words[i] == "packed" && i > 0 && LoosePackedWords.Contains(words[i - 1])
                    ? "unpacked"
                    : PortionPreparations.FromWord(words[i]);
            if (preparation is not null && !found.Contains(preparation))
                found.Add(preparation);
        }
        return found;
    }

    private static (string Size, int Length)? FindSizeAt(List<string> words, int index) =>
        words[index] switch
        {
            "small" => ("small", 1),
            "medium" => ("medium", 1),
            "large" => ("large", 1),
            "extra-large" => ("extra-large", 1),
            "extra" when index + 1 < words.Count && words[index + 1] == "large" => (
                "extra-large",
                2
            ),
            _ => null,
        };

    private static List<string> SplitWords(string text) =>
        [.. WordPattern().Matches(text).Select(m => m.Value)];

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parentheses();

    [GeneratedRegex(@"\p{L}+(?:-\p{L}+)*")]
    private static partial Regex WordPattern();
}
