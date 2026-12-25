using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KungFood.Web.PublicPages;

/// <summary>
/// Chooses the drawn cover of a title as the web app's <c>chooseCover</c> does, from the same data file. The rows of
/// <c>src/fixtures/recipe-covers.json</c> hold the two together.
/// </summary>
internal static partial class PublicCoverChoice
{
    private static readonly CoverData Data = JsonSerializer.Deserialize<CoverData>(
        PublicResources.ReadBytes("recipeCovers.json"),
        JsonSerializerOptions.Web
    )!;

    private static readonly Dictionary<string, string> DrawingsByWord = MapWordsToDrawings();

    public static DrawnCover ChooseCover(string title)
    {
        var plain = LowerAsBrowsersDo(
            MatchMarks()
                .Replace(
                    MatchUnfoldable().Replace(title, " ").Normalize(NormalizationForm.FormD),
                    ""
                )
        );
        foreach (var word in MatchNonLetters().Split(plain))
        foreach (var singular in ListSingulars(word))
            if (DrawingsByWord.TryGetValue(singular, out var named))
                return new DrawnCover(named, named);

        var hash = HashText(LowerAsBrowsersDo(title.Trim()));
        return new DrawnCover(
            hash % 2 == 1 ? "pot" : "plate",
            Data.Borrowed[(int)((hash >> 1) % (uint)Data.Borrowed.Count)]
        );
    }

    public static CoverShapes FindShapes(string drawing) => Data.Drawings[drawing];

    private static Dictionary<string, string> MapWordsToDrawings()
    {
        var drawings = new Dictionary<string, string>();
        foreach (var (drawing, words) in Data.Words)
        foreach (var word in words.Split(' '))
            drawings[word] = drawing;
        return drawings;
    }

    private static string[] ListSingulars(string word) =>
        [
            word,
            RemoveEnding(word, "s", ""),
            RemoveEnding(word, "es", ""),
            RemoveEnding(word, "ies", "y"),
        ];

    private static string RemoveEnding(string word, string ending, string instead) =>
        word.EndsWith(ending, StringComparison.Ordinal) ? word[..^ending.Length] + instead : word;

    /// <summary>Lower-cases as JavaScript does, which differs from .NET for a dotted capital I and a final sigma.</summary>
    private static string LowerAsBrowsersDo(string text) =>
        MatchFinalSigma().Replace(text.Replace("İ", "i̇"), "ς").ToLowerInvariant();

    /// <summary>FNV-1a over UTF-16 code units.</summary>
    private static uint HashText(string text)
    {
        var hash = 0x811c9dc5;
        foreach (var unit in text)
            hash = unchecked((hash ^ unit) * 0x01000193);
        return hash;
    }

    /// <summary>Matches what <see cref="string.Normalize()"/> may throw on: U+FFFE and surrogates, none of which spells a food.</summary>
    [GeneratedRegex(@"[\uFFFE\p{Cs}]")]
    private static partial Regex MatchUnfoldable();

    [GeneratedRegex(@"\p{M}")]
    private static partial Regex MatchMarks();

    [GeneratedRegex("[^a-z]+")]
    private static partial Regex MatchNonLetters();

    [GeneratedRegex(@"(?<=\p{L}[\p{M}'’]*)Σ(?![\p{M}'’]*\p{L})")]
    private static partial Regex MatchFinalSigma();
}
