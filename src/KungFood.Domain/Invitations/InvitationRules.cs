using KungFood.Domain.Text;

namespace KungFood.Domain.Invitations;

public static class InvitationRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public static IssuedInvitation Issue(
        Guid id,
        Guid householdId,
        Guid createdBy,
        DateTimeOffset now
    ) => new(new Invitation(id, householdId, createdBy, now, now + Lifetime), UrlSafeToken.New());

    /// <summary>The SHA-256 of the token, which is all that is stored. Null for text that cannot be a token we issued.</summary>
    public static byte[]? HashOf(string? token) => UrlSafeToken.HashOf(token);
}
