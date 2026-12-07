namespace KungFood.Contracts;

/// <summary>Who is registering.</summary>
/// <param name="Email">The address to register under.</param>
/// <param name="DisplayName">What the household calls them.</param>
public sealed record NewAccount(string? Email, string? DisplayName);
