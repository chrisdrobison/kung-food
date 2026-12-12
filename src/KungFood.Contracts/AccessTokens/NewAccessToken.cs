namespace KungFood.Contracts;

/// <summary>An access token to make.</summary>
/// <param name="Name">What the token is for, such as `Claude Code on my laptop`: 1 to 60 characters, no control characters.</param>
public sealed record NewAccessToken(string? Name);
