namespace KungFood.Domain.Imports;

public static class ImportRules
{
    public const int UrlMaxLength = 2048;

    public const int TextMaxLength = 100_000;

    public const int FileMaxBytes = 10 * 1024 * 1024;

    public const int FileNameMaxLength = 200;

    /// <summary>The largest page a browser may send as the page it has open.</summary>
    public const int PageMaxBytes = 5 * 1024 * 1024;

    /// <summary>The most pages of a scanned PDF a model is asked to read in one call.</summary>
    public const int ScanMaxPages = 10;

    /// <summary>The most pictures (a photo is one) a model is asked to read in one call.</summary>
    public const int ScanMaxImages = 10;

    /// <summary>The longest edge of a picture sent to a model. Above the 1,568 px Anthropic reads and within the 2,048 px OpenAI reads at high detail, so print stays legible and no provider shrinks it further than it would anyway.</summary>
    public const int ScanMaxEdge = 2000;

    public const int ScanJpegQuality = 85;

    /// <summary>The most recipes found in one document that are offered for a choice; more fails the import.</summary>
    public const int MaxFoundRecipes = 50;

    /// <summary>The place of the child import that holds the whole document as one recipe.</summary>
    public const int WholeIndex = -1;

    /// <summary>The most imports the queue of unfinished imports lists.</summary>
    public const int QueueMaxItems = 50;

    /// <summary>The pasted text with line endings made <c>\n</c> and otherwise as pasted, or null when it is blank or longer than <see cref="TextMaxLength"/> characters.</summary>
    public static string? ParseText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var plain = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return plain.Length <= TextMaxLength ? plain : null;
    }

    /// <summary>The address to import: absolute, <c>http</c> or <c>https</c>, with a host and no user-info. Null otherwise.</summary>
    public static Uri? ParseSource(string? text) =>
        text?.Trim() is { Length: > 0 and <= UrlMaxLength } trimmed
        && Uri.TryCreate(trimmed, UriKind.Absolute, out var url)
        && url.Scheme is "http" or "https"
        && url.UserInfo.Length == 0
        && url.Host.Length > 0
            ? url
            : null;
}
