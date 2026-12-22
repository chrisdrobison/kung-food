namespace KungFood.DataSources.RecipePages;

internal static class PageUrls
{
    /// <summary>
    /// The address as an absolute http or https one: an absolute address is returned as the page wrote it, a relative one is
    /// resolved against the page. Null when there is none.
    /// </summary>
    public static string? ResolveAbsolute(string? raw, Uri pageUrl)
    {
        var text = TextCleaner.CleanUrl(raw);
        if (text.Length == 0)
            return null;

        if (Uri.TryCreate(text, UriKind.Absolute, out var absolute) && IsWeb(absolute))
            return text;

        return Uri.TryCreate(pageUrl, text, out var resolved) && IsWeb(resolved)
            ? resolved.AbsoluteUri
            : null;
    }

    private static bool IsWeb(Uri uri) => uri.Scheme is "http" or "https";
}
