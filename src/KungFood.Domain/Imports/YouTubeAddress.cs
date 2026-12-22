using System.Text.RegularExpressions;

namespace KungFood.Domain.Imports;

/// <summary>Which addresses name one YouTube video. A playlist, a channel or a search names none.</summary>
public static partial class YouTubeAddress
{
    private static readonly HashSet<string> Sites = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "music.youtube.com",
        "youtube-nocookie.com",
        "www.youtube-nocookie.com",
    };

    private static readonly HashSet<string> ShortSites = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtu.be",
        "www.youtu.be",
    };

    public static string? VideoIdOf(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme is not ("http" or "https"))
            return null;

        var path = url.AbsolutePath.Trim('/').Split('/');
        var id =
            ShortSites.Contains(url.Host) ? (path is [var only] ? only : null)
            : !Sites.Contains(url.Host) ? null
            : path switch
            {
                ["watch"] => QueryValue(url.Query, "v"),
                ["shorts" or "live" or "embed", var named] => named,
                _ => null,
            };

        return id is not null && VideoId().IsMatch(id) ? id : null;
    }

    public static Uri PageOf(string videoId) => new($"https://www.youtube.com/watch?v={videoId}");

    private static string? QueryValue(string query, string name) =>
        query
            .TrimStart('?')
            .Split('&')
            .Select(part => part.Split('=', 2))
            .FirstOrDefault(pair => pair.Length == 2 && pair[0] == name)
            ?[1];

    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}\z")]
    private static partial Regex VideoId();
}
