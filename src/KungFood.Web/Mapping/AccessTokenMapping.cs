using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class AccessTokenMapping
{
    public static AccessTokenDetail ToDetail(this Domain.AccessTokens.AccessToken token) =>
        new(token.Id, token.Name, token.CreatedAt, token.LastUsedAt);

    public static MadeAccessToken ToMade(this Domain.AccessTokens.IssuedAccessToken issued) =>
        new(issued.Token.Id, issued.Token.Name, issued.Token.CreatedAt, issued.Secret);
}
