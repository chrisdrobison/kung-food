using System.Text.RegularExpressions;

namespace KungFood.DataSources.YtDlp;

/// <summary>
/// Which of a video's captions to read: one a person wrote in the video's language, else the one YouTube made in it, else
/// English a person wrote, else the first a person wrote. A translation YouTube made is never chosen.
/// </summary>
internal static partial class CaptionLanguage
{
    private const string OriginalEnding = "-orig";

    public static string? Choose(
        IReadOnlyList<string> written,
        IReadOnlyList<string> automatic,
        string? language
    )
    {
        var people = written.Where(key => LanguageCode().IsMatch(key)).ToList();
        var original = automatic.FirstOrDefault(key =>
            LanguageCode().IsMatch(key) && key.EndsWith(OriginalEnding, StringComparison.Ordinal)
        );
        var spoken = original?[..^OriginalEnding.Length] ?? language;

        return (spoken is null ? null : In(people, spoken))
            ?? original
            ?? In(people, "en")
            ?? people.FirstOrDefault();
    }

    private static string? In(List<string> keys, string language) =>
        keys.FirstOrDefault(key => key == language)
        ?? keys.FirstOrDefault(key => Primary(key) == Primary(language));

    private static string Primary(string language) => language.Split('-')[0];

    [GeneratedRegex(@"^[A-Za-z0-9-]+\z")]
    private static partial Regex LanguageCode();
}
