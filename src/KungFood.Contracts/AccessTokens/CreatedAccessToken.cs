using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An access token just made, with its secret, shown once. It cannot be read again.</summary>
/// <param name="Id">The token's id, used to revoke it.</param>
/// <param name="Name">What the member called it.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="Permissions">What it may do besides reading: any of `ChangeShoppingList`, `ChangeWeekPlan`, `ChangeRecipes` and `ChangeCookLog`; none when it only reads.</param>
/// <param name="Secret">The token, `kf_` and 43 URL-safe characters. Whoever holds it can read the household's recipes, plan and shopping list as this member, and do what its permissions add.</param>
/// <param name="ExpiresAt">When it stops working. Absent for a token that never does.</param>
public sealed record CreatedAccessToken(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Permissions,
    string Secret,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? ExpiresAt = null
);
