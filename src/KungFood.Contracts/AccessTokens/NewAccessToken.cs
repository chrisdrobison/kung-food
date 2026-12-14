namespace KungFood.Contracts;

/// <summary>An access token to make.</summary>
/// <param name="Name">What the token is for, such as `Claude Code on my laptop`: 1 to 60 characters, no control characters.</param>
/// <param name="Permissions">What the token may do besides reading: any of `ChangeShoppingList`, `ChangeWeekPlan`, `ChangeRecipes` and `ChangeCookLog`, each once. Read only when left out or empty. They cannot be changed later.</param>
/// <param name="Lifetime">How long the token works from now: `Days30`, `Days90`, `Year` or `Never`. `Days90` when left out. It cannot be changed later.</param>
public sealed record NewAccessToken(
    string? Name,
    IReadOnlyList<string>? Permissions = null,
    string? Lifetime = null
);
