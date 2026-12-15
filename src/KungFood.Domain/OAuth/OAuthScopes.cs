using KungFood.Domain.AccessTokens;

namespace KungFood.Domain.OAuth;

/// <summary>The scopes a client may ask for, one to one with the permissions of an access token. Reading needs no scope.</summary>
public static class OAuthScopes
{
    public const string ShoppingWrite = "shopping:write";
    public const string PlanWrite = "plan:write";
    public const string RecipesWrite = "recipes:write";
    public const string CookLogWrite = "cooklog:write";
    public const string OfflineAccess = "offline_access";

    private static readonly (string Scope, AccessTokenPermissions Permission)[] Pairs =
    [
        (ShoppingWrite, AccessTokenPermissions.ChangeShoppingList),
        (PlanWrite, AccessTokenPermissions.ChangeWeekPlan),
        (RecipesWrite, AccessTokenPermissions.ChangeRecipes),
        (CookLogWrite, AccessTokenPermissions.ChangeCookLog),
    ];

    public static IReadOnlyList<string> Supported { get; } =
    [.. Pairs.Select(p => p.Scope), OfflineAccess];

    /// <summary>The permissions the scopes name; a scope that is not one of ours names none.</summary>
    public static AccessTokenPermissions PermissionsOf(IEnumerable<string> scopes) =>
        Pairs
            .Where(p => scopes.Contains(p.Scope))
            .Aggregate(AccessTokenPermissions.ReadOnly, (all, p) => all | p.Permission);

    /// <summary>The scopes of the permissions, in a fixed order.</summary>
    public static IReadOnlyList<string> ScopesOf(AccessTokenPermissions permissions) =>
        [.. Pairs.Where(p => (permissions & p.Permission) == p.Permission).Select(p => p.Scope)];

    /// <summary>The scopes a client asked for in a request's <c>scope</c> value, those of ours only, each once.</summary>
    public static IReadOnlyList<string> RequestedIn(string? scope) =>
        [
            .. (scope ?? "")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(Supported.Contains)
                .Distinct(),
        ];

    /// <summary>
    /// The scopes a grant carries: those of the permissions the member chose, and always offline access. The member's Allow is consent to a
    /// connection that lasts, whatever the client asked for; a client that sends no scope would otherwise have to sign in again every hour.
    /// </summary>
    public static IReadOnlyList<string> GrantedFor(AccessTokenPermissions chosen) =>
        [.. ScopesOf(chosen), OfflineAccess];
}
