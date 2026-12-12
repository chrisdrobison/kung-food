using KungFood.Contracts;
using KungFood.Domain.AccessTokens;

namespace KungFood.Web.Mapping;

internal static class AccessTokenMapping
{
    public static AccessTokenDetail ToDetail(this Domain.AccessTokens.AccessToken token) =>
        new(
            token.Id,
            token.Name,
            token.CreatedAt,
            token.Permissions.ToContract(),
            token.LastUsedAt
        );

    public static MadeAccessToken ToMade(this IssuedAccessToken issued) =>
        new(
            issued.Token.Id,
            issued.Token.Name,
            issued.Token.CreatedAt,
            issued.Token.Permissions.ToContract(),
            issued.Secret
        );

    public static AccessTokenPermissions ToDomain(this AccessTokenPermission permission) =>
        permission switch
        {
            AccessTokenPermission.ReadOnly => AccessTokenPermissions.ReadOnly,
            AccessTokenPermission.ChangeShoppingList => AccessTokenPermissions.ChangeShoppingList,
            _ => (AccessTokenPermissions)(-1),
        };

    private static AccessTokenPermission ToContract(this AccessTokenPermissions permissions) =>
        permissions.HasFlag(AccessTokenPermissions.ChangeShoppingList)
            ? AccessTokenPermission.ChangeShoppingList
            : AccessTokenPermission.ReadOnly;
}
