using System.Security.Cryptography;
using System.Text;

namespace KungFood.Domain.Text;

/// <summary>A secret that is 32 random bytes as 43 URL-safe characters, of which only the SHA-256 is stored.</summary>
public static class UrlSafeToken
{
    private const int Bytes = 32;
    private const int Length = 43;

    public static string New() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(Bytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    /// <summary>The SHA-256 of the token. Null for text that cannot be a token <see cref="New"/> made.</summary>
    public static byte[]? HashOf(string? token) =>
        token is { Length: Length } && token.All(IsUrlSafe)
            ? SHA256.HashData(Encoding.ASCII.GetBytes(token))
            : null;

    private static bool IsUrlSafe(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';
}
