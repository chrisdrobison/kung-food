using KungFood.Domain.Text;

namespace KungFood.Domain.CookbookSharing;

public static class CookbookShareRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    public static IssuedCookbookShare Issue(
        Guid id,
        Guid cookbookId,
        Guid createdBy,
        DateTimeOffset now,
        CookbookShareRole role = CookbookShareRole.Viewer
    ) =>
        new(
            new CookbookShare(id, cookbookId, createdBy, now, now + Lifetime, role),
            UrlSafeToken.Generate()
        );

    /// <summary>The SHA-256 of the token, which is all that is stored. Null for text that cannot be a token we issued.</summary>
    public static byte[]? HashToken(string? token) => UrlSafeToken.HashToken(token);
}
