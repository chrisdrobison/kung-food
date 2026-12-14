using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An access token a member made. It never carries the secret.</summary>
/// <param name="Id">The token's id, used to revoke it.</param>
/// <param name="Name">What the member called it.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="Permissions">What it may do besides reading: any of `ChangeShoppingList`, `ChangeWeekPlan`, `ChangeRecipes` and `ChangeCookLog`; none when it only reads.</param>
/// <param name="LastUsedAt">When it was last used, to within a minute. Absent until it is first used.</param>
/// <param name="ExpiresAt">When it stops working. Absent for a token that never does. A token past this instant is refused at `/mcp` and can still be revoked.</param>
public sealed record AccessTokenDetail(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Permissions,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? LastUsedAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        DateTimeOffset? ExpiresAt = null
);
