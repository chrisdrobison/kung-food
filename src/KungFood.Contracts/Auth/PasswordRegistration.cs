namespace KungFood.Contracts;

/// <summary>Who is registering with a password.</summary>
/// <param name="Email">The address to register under.</param>
/// <param name="DisplayName">What the household calls them.</param>
/// <param name="Password">12 to 128 characters, counted as typed.</param>
public sealed record PasswordRegistration(string? Email, string? DisplayName, string? Password);
