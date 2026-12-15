using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>An app a member allowed to use the household through `/mcp` by signing in.</summary>
/// <param name="Id">The connection's id, used to end it.</param>
/// <param name="ClientHost">The host of the app's address, which is who it is.</param>
/// <param name="ClientName">What the app calls itself. Anyone can claim any name.</param>
/// <param name="HouseholdId">The household it was allowed in.</param>
/// <param name="Permissions">What it may do besides reading: any of `ChangeShoppingList`, `ChangeWeekPlan`, `ChangeRecipes` and `ChangeCookLog`; none when it only reads.</param>
/// <param name="CreatedAt">When it was allowed.</param>
/// <param name="HouseholdName">The household's name. Absent when the member no longer belongs to it.</param>
public sealed record OAuthConnectionDetail(
    Guid Id,
    string ClientHost,
    string ClientName,
    Guid HouseholdId,
    IReadOnlyList<string> Permissions,
    DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? HouseholdName = null
);
