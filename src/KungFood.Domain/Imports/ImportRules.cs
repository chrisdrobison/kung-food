namespace KungFood.Domain.Imports;

public static class ImportRules
{
    public const int UrlMaxLength = 2048;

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
