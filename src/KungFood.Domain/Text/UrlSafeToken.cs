using System.Security.Cryptography;
using System.Text;

namespace KungFood.Domain.Text;

/// <summary>A secret that is 32 random bytes as 43 URL-safe characters, of which only the SHA-256 is stored.</summary>
public static class UrlSafeToken
{
    private const int Bytes = 32;
    private const int Length = 43;

    public static string Generate() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(Bytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    /// <summary>The SHA-256 of the token. Null for text that cannot be a token <see cref="Generate"/> made.</summary>
    public static byte[]? HashToken(string? token) =>
        IsToken(token) ? SHA256.HashData(Encoding.ASCII.GetBytes(token!)) : null;

    /// <summary>Whether the text has the shape of a token <see cref="Generate"/> makes.</summary>
    public static bool IsToken(string? text) => text is { Length: Length } && text.All(IsUrlSafe);

    private static bool IsUrlSafe(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';
}
