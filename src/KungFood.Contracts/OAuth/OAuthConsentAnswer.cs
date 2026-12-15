namespace KungFood.Contracts;

/// <summary>The member's answer to a client's request to connect.</summary>
/// <param name="Query">The query string the client's authorization request came with, as the page received it.</param>
/// <param name="Allow">True to allow, false to deny.</param>
/// <param name="HouseholdId">The household to allow it in. Needed to allow.</param>
/// <param name="Permissions">What to allow besides reading: any of `ChangeShoppingList`, `ChangeWeekPlan`, `ChangeRecipes` and `ChangeCookLog`, each once. Read only when left out or empty.</param>
public sealed record OAuthConsentAnswer(
    string? Query,
    bool Allow,
    Guid? HouseholdId = null,
    IReadOnlyList<string>? Permissions = null
);
