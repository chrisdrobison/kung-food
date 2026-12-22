using System.Net;
using System.Text.RegularExpressions;

namespace KungFood.DataSources.RecipePages;

/// <summary>Cleans the text of a value without rewording it: entities decoded, tags stripped, whitespace collapsed.</summary>
internal static partial class TextCleaner
{
    private const int TimeoutMilliseconds = 2000;

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "br",
        "p",
        "div",
        "li",
        "ul",
        "ol",
        "tr",
        "h1",
        "h2",
        "h3",
        "h4",
        "h5",
        "h6",
    };

    private static readonly char[] InvisibleEdges = [' ', '\u200B', '\u200D', '\uFEFF'];

    [GeneratedRegex(
        @"&(?:#[0-9]+|#[xX][0-9a-fA-F]+|[a-zA-Z][a-zA-Z0-9]*);",
        RegexOptions.None,
        TimeoutMilliseconds
    )]
    private static partial Regex Entity();

    [GeneratedRegex(
        @"</?([a-zA-Z][a-zA-Z0-9]*)[^<>]{0,1000}>",
        RegexOptions.None,
        TimeoutMilliseconds
    )]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+", RegexOptions.None, TimeoutMilliseconds)]
    private static partial Regex Whitespace();

    /// <summary>The text on one line; empty when nothing is left.</summary>
    public static string Clean(string? text) => Collapse(Strip(Decode(text), " "));

    /// <summary>The non-empty lines of the text, each cleaned; a break tag or a paragraph also ends a line.</summary>
    public static IReadOnlyList<string> CleanLines(string? text) =>
        [
            .. Strip(Decode(text), "\n")
                .Split(['\r', '\n'])
                .Select(Collapse)
                .Where(line => line.Length > 0),
        ];

    /// <summary>An address with its entities decoded and its edges trimmed.</summary>
    public static string CleanUrl(string? text) => Decode(text).Trim();

    private static string Decode(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return "";

        for (var round = 0; round < 2 && Entity().IsMatch(text); round++)
            text = WebUtility.HtmlDecode(text);

        return text;
    }

    private static string Strip(string text, string blockSeparator) =>
        Tag()
            .Replace(text, match =>
                BlockTags.Contains(match.Groups[1].Value) ? blockSeparator : ""
            );

    private static string Collapse(string text) =>
        Whitespace().Replace(text, " ").Trim(InvisibleEdges);
}
