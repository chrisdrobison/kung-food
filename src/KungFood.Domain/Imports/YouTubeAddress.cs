using System.Text.RegularExpressions;

namespace KungFood.Domain.Imports;

/// <summary>Recognises and builds the addresses of YouTube videos.</summary>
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

    /// <summary>
    /// Returns the id of the video an address names, or null when it names none, as for another site, a playlist, a channel or a
    /// search.
    /// </summary>
    public static string? FindVideoId(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme is not ("http" or "https"))
            return null;

        var path = url.AbsolutePath.Trim('/').Split('/');
        var id =
            ShortSites.Contains(url.Host) ? (path is [var only] ? only : null)
            : !Sites.Contains(url.Host) ? null
            : path switch
            {
                ["watch"] => GetQueryValue(url.Query, "v"),
                ["shorts" or "live" or "embed", var named] => named,
                _ => null,
            };

        return id is not null && VideoIdPattern.IsMatch(id) ? id : null;
    }

    /// <summary>Builds the address of the page that plays a video.</summary>
    public static Uri BuildWatchUrl(string videoId) =>
        new($"https://www.youtube.com/watch?v={videoId}");

    private static string? GetQueryValue(string query, string name) =>
        query
            .TrimStart('?')
            .Split('&')
            .Select(part => part.Split('=', 2))
            .FirstOrDefault(pair => pair.Length == 2 && pair[0] == name)
            ?[1];

    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}\z")]
    private static partial Regex VideoIdPattern { get; }
}
