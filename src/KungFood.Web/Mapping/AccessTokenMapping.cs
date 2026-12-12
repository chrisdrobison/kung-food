using KungFood.Contracts;
using KungFood.Domain.AccessTokens;

namespace KungFood.Web.Mapping;

internal static class AccessTokenMapping
{
    public static AccessTokenDetail ToDetail(this Domain.AccessTokens.AccessToken token) =>
        new(token.Id, token.Name, token.CreatedAt, token.Permissions.ToNames(), token.LastUsedAt);

    public static MadeAccessToken ToMade(this IssuedAccessToken issued) =>
        new(
            issued.Token.Id,
            issued.Token.Name,
            issued.Token.CreatedAt,
            issued.Token.Permissions.ToNames(),
            issued.Secret
        );

    /// <summary>The permissions the names stand for; a value no flag set can equal when a name is unknown or repeated.</summary>
    public static AccessTokenPermissions ToDomain(this IReadOnlyList<string>? names)
    {
        var held = AccessTokenPermissions.ReadOnly;
        foreach (var name in names ?? [])
        {
            var named = Enum.GetValues<AccessTokenPermissions>()
                .Where(p => p != AccessTokenPermissions.ReadOnly)
                .Cast<AccessTokenPermissions?>()
                .FirstOrDefault(p => p.ToString() == name);
            if (named is not { } one || held.HasFlag(one))
                return (AccessTokenPermissions)(-1);
            held |= one;
        }
        return held;
    }

    private static IReadOnlyList<string> ToNames(this AccessTokenPermissions permissions) =>
        [
            .. Enum.GetValues<AccessTokenPermissions>()
                .Where(p => p != AccessTokenPermissions.ReadOnly && permissions.HasFlag(p))
                .Select(p => p.ToString()),
        ];
}
