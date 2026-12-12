namespace KungFood.Contracts;

/// <summary>An access token just made, with its secret, shown once. It cannot be read again.</summary>
/// <param name="Id">The token's id, used to revoke it.</param>
/// <param name="Name">What the member called it.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="Permission">What it may do besides reading.</param>
/// <param name="Secret">The token, `kf_` and 43 URL-safe characters. Whoever holds it can read the household's recipes, plan and shopping list as this member, and do what its permission adds.</param>
public sealed record MadeAccessToken(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    AccessTokenPermission Permission,
    string Secret
);
