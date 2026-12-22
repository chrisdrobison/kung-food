using System.Text;
using System.Text.RegularExpressions;

namespace KungFood.Domain.Imports;

/// <summary>Turns the bytes of a page into text the way a browser would: a byte-order mark, else the served charset, else a declaration in the first 1024 bytes, else UTF-8.</summary>
public static partial class PageText
{
    private const int DeclarationWindow = 1024;

    [GeneratedRegex(
        """<meta\s[^>]*?charset\s*=\s*["']?\s*([\w.:\-]+)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex CharsetDeclaration();

    public static string Decode(ReadOnlySpan<byte> content, string? charset = null)
    {
        if (DetectByteOrderMark(content) is { } marked)
            return marked.Encoding.GetString(content[marked.Length..]);

        if (!string.IsNullOrWhiteSpace(charset))
            return (FindEncoding(charset.Trim().Trim('"', '\'')) ?? Encoding.UTF8).GetString(
                content
            );

        // A page that declares itself UTF-16 in ASCII-compatible markup is read as UTF-8, as browsers do.
        var declared = FindEncoding(
            FindDeclaredCharset(content[..Math.Min(content.Length, DeclarationWindow)])
        );
        return (
            declared is { CodePage: not (1200 or 1201 or 12000 or 12001) }
                ? declared
                : Encoding.UTF8
        ).GetString(content);
    }

    private static (Encoding Encoding, int Length)? DetectByteOrderMark(
        ReadOnlySpan<byte> content
    ) =>
        content switch
        {
            [0xEF, 0xBB, 0xBF, ..] => (Encoding.UTF8, 3),
            [0xFF, 0xFE, 0x00, 0x00, ..] => (new UTF32Encoding(false, true), 4),
            [0x00, 0x00, 0xFE, 0xFF, ..] => (new UTF32Encoding(true, true), 4),
            [0xFF, 0xFE, ..] => (Encoding.Unicode, 2),
            [0xFE, 0xFF, ..] => (Encoding.BigEndianUnicode, 2),
            _ => null,
        };

    private static string? FindDeclaredCharset(ReadOnlySpan<byte> start) =>
        CharsetDeclaration().Match(Encoding.Latin1.GetString(start)) is { Success: true } match
            ? match.Groups[1].Value
            : null;

    private static Encoding? FindEncoding(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        // Browsers read these labels as windows-1252.
        var label = name.ToLowerInvariant() is "iso-8859-1" or "latin1" or "us-ascii" or "ascii"
            ? "windows-1252"
            : name;
        try
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(label)
                ?? Encoding.GetEncoding(label);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
