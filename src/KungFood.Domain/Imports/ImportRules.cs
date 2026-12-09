namespace KungFood.Domain.Imports;

public static class ImportRules
{
    public const int UrlMaxLength = 2048;

    public const int TextMaxLength = 100_000;

    public const int FileMaxBytes = 10 * 1024 * 1024;

    public const int FileNameMaxLength = 200;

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
