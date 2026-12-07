using System.Security.Cryptography;
using System.Text;

namespace KungFood.Domain.Invitations;

public static class InvitationRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private const int TokenBytes = 32;
    private const int TokenLength = 43;

    public static IssuedInvitation Issue(
        Guid id,
        Guid householdId,
        Guid createdBy,
        DateTimeOffset now
    ) => new(new Invitation(id, householdId, createdBy, now, now + Lifetime), NewToken());

    /// <summary>The SHA-256 of the token, which is all that is stored. Null for text that cannot be a token we issued.</summary>
    public static byte[]? HashOf(string? token) =>
        token is { Length: TokenLength } && token.All(IsUrlSafe)
            ? SHA256.HashData(Encoding.ASCII.GetBytes(token))
            : null;

    private static string NewToken() =>
        Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(TokenBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static bool IsUrlSafe(char c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';
}
