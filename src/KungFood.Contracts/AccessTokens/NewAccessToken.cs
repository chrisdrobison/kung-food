namespace KungFood.Contracts;

/// <summary>An access token to make.</summary>
/// <param name="Name">What the token is for, such as `Claude Code on my laptop`: 1 to 60 characters, no control characters.</param>
/// <param name="Permission">What the token may do besides reading. Read only when left out. It cannot be changed later.</param>
public sealed record NewAccessToken(
    string? Name,
    AccessTokenPermission Permission = AccessTokenPermission.ReadOnly
);
