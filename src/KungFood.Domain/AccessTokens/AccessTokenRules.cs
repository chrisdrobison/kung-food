using System.Security.Cryptography;
using System.Text;

namespace KungFood.Domain.AccessTokens;

public static class AccessTokenRules
{
    public const string Prefix = "kf_";
    public const int MaxPerMember = 10;
    public const int NameMaxLength = 60;
    public static readonly TimeSpan LastUsedInterval = TimeSpan.FromMinutes(1);

    private const int SecretBytes = 32;
    private const int SecretLength = 43;

    /// <summary>A new secret: the prefix and 256 random bits, URL-safe.</summary>
    public static string GenerateSecret() =>
        Prefix
        + Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    /// <summary>The SHA-256 of the secret, which is all that is stored. Null for text that cannot be a secret we issued.</summary>
    public static byte[]? HashSecret(string? secret) =>
        secret is not null
        && secret.Length == Prefix.Length + SecretLength
        && secret.StartsWith(Prefix, StringComparison.Ordinal)
        && secret.AsSpan(Prefix.Length).IndexOfAnyExcept(UrlSafe) < 0
            ? SHA256.HashData(Encoding.ASCII.GetBytes(secret))
            : null;

    /// <summary>The name trimmed, or null when it is blank, too long or has a control character.</summary>
    public static string? CleanName(string? name) =>
        name?.Trim() is { Length: > 0 and <= NameMaxLength } trimmed && !trimmed.Any(char.IsControl)
            ? trimmed
            : null;

    public const AccessTokenPermissions AllPermissions =
        AccessTokenPermissions.ChangeShoppingList
        | AccessTokenPermissions.ChangeWeekPlan
        | AccessTokenPermissions.ChangeRecipes
        | AccessTokenPermissions.ChangeCookLog;

    /// <summary>True when every permission in <paramref name="needed"/> is one this token has been given.</summary>
    public static bool HasPermissions(AccessTokenPermissions held, AccessTokenPermissions needed) =>
        (held & needed) == needed;

    /// <summary>True when the value uses only permissions that exist.</summary>
    public static bool IsDefined(AccessTokenPermissions permissions) =>
        (permissions & ~AllPermissions) == 0;

    public const AccessTokenLifetime DefaultLifetime = AccessTokenLifetime.Days90;

    /// <summary>When a token made at <paramref name="now"/> with this lifetime stops working; null when it never does.</summary>
    public static DateTimeOffset? ComputeExpiry(AccessTokenLifetime lifetime, DateTimeOffset now) =>
        lifetime switch
        {
            AccessTokenLifetime.Days30 => now.AddDays(30),
            AccessTokenLifetime.Days90 => now.AddDays(90),
            AccessTokenLifetime.Year => now.AddYears(1),
            _ => null,
        };

    public static bool IsDefined(AccessTokenLifetime lifetime) => Enum.IsDefined(lifetime);

    /// <summary>True from the instant a token expires; a token with no expiry never is.</summary>
    public static bool IsExpired(DateTimeOffset? expiresAt, DateTimeOffset now) => expiresAt <= now;

    private static readonly System.Buffers.SearchValues<char> UrlSafe =
        System.Buffers.SearchValues.Create(
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_"
        );
}
