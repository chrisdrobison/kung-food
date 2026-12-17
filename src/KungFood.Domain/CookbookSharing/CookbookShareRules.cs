using KungFood.Domain.Text;

namespace KungFood.Domain.CookbookSharing;

public static class CookbookShareRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public static IssuedCookbookShare Issue(
        Guid id,
        Guid cookbookId,
        Guid createdBy,
        DateTimeOffset now
    ) => new(new CookbookShare(id, cookbookId, createdBy, now, now + Lifetime), UrlSafeToken.New());

    /// <summary>The SHA-256 of the token, which is all that is stored. Null for text that cannot be a token we issued.</summary>
    public static byte[]? HashOf(string? token) => UrlSafeToken.HashOf(token);
}
