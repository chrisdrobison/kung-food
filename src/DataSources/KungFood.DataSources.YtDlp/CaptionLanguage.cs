using System.Text.RegularExpressions;

namespace KungFood.DataSources.YtDlp;

/// <summary>
/// Chooses which of a video's captions to read.
/// </summary>
internal static partial class CaptionLanguage
{
    private const string OriginalEnding = "-orig";

    /// <summary>
    /// Returns the key of the captions a person wrote in the video's language, else of those YouTube made in it, else of English
    /// a person wrote, else of the first a person wrote. Returns null when there are none of these; a translation YouTube made is
    /// never returned.
    /// </summary>
    public static string? Choose(
        IReadOnlyList<string> written,
        IReadOnlyList<string> automatic,
        string? language
    )
    {
        var people = written.Where(key => LanguageCodePattern.IsMatch(key)).ToList();
        var original = automatic.FirstOrDefault(key =>
            LanguageCodePattern.IsMatch(key)
            && key.EndsWith(OriginalEnding, StringComparison.Ordinal)
        );
        var spoken = original?[..^OriginalEnding.Length] ?? language;

        return (spoken is null ? null : FindKeyFor(people, spoken))
            ?? original
            ?? FindKeyFor(people, "en")
            ?? people.FirstOrDefault();
    }

    private static string? FindKeyFor(List<string> keys, string language) =>
        keys.FirstOrDefault(key => key == language)
        ?? keys.FirstOrDefault(key => GetPrimaryLanguage(key) == GetPrimaryLanguage(language));

    private static string GetPrimaryLanguage(string language) => language.Split('-')[0];

    [GeneratedRegex(@"^[A-Za-z0-9-]+\z")]
    private static partial Regex LanguageCodePattern { get; }
}
